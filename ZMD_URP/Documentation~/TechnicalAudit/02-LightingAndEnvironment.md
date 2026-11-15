# 光照、环境与颜色域审核

## CP 与骨架参考帧（LIGHT-001、002）

实现：`EndfieldIlluminationProfile`、`EndfieldIlluminationPublisher`、`EndfieldSkinReferenceFrame`、`EndfieldHairReferenceFrame` 与相关 HLSL。profile 保存的是可追溯的 source-static stack；constructor fallback 必须逐字段标记。它不是从 material sidecar 自动恢复的 live CP。

当前女管选择 CharInfo priority30000、upper override30001 及 actor `volume_overview`；CP11 来自当前最终渲染相机，保留 pitch/yaw 算法。CustomTint 的 native AutoTint 输出不能再做一次 HSV 处理。CP13.w 只缩放对应 native specular，不重复乘 Face Highlight/Eye MatCap；Eye CP13.xyz 是另一项。

原 palette header 使用有效 renderer.rootBone.localToWorld，否则 renderer Transform。当前12 renderer有6组 frame，导出 rest→native rest 的修正随动画发布；不是统一 head transform。144 帧独立 `.anim` 曲线审计证明该映射对已采样曲线成立，不能推出原游戏 camera event 时刻的 GPU palette 完全相同。

来源：[IlluminationIntegration](../Archive/2026-11/IlluminationIntegration.md)、[IlluminationNativeAudit](../Archive/2026-11/IlluminationNativeAudit.md)、[SavedSkinningBindingNativeAudit](../Archive/2026-11/SavedSkinningBindingNativeAudit.md)。Auto IV、天气、live exposure/Sun、全部 actor state 继续开放。

## 直接光、环境与 LUT（LIGHT-010、011）

原主光/ambient/tint/radiance 在主入口计算一次，不叠普通 URP SH/ReflectionProbe 后再称原生。Body/Face/Cloth/Hair/Iris/Brow 的不同 gate 保留。原手动 EV0 exposure=(1,1) 是 settled target，不等于曝光转场已复现。

Cloth 的 `T_hdri_reflection_char_01` 是原 BC6H 128²、6 faces×8 mips、131,232 bytes；48 raw slices 独立重载验证。它与 Goo Blender 舞台的 reflection/equirect 贴图没有同源结论，不能替用。原 Cube face order、mip、CP16 yaw、LOD 与 rational BRDF 分别核对。

skin LUT 是表面暗部/底色运算，与最终屏幕调色 LUT 分开。前者使用原 skin Texture2D settings 与 family consumer；后者有自己的 N32/RGBA16F/source target、display域、exposure 和环境候选身份。

来源：[EnvironmentNativeAudit](../Archive/2026-11/EnvironmentNativeAudit.md)、[OriginalPostInputAudit](../Archive/2026-11/OriginalPostInputAudit.md)、[ColorTransportAudit](../Archive/2026-11/ColorTransportAudit.md)。非零 Cube 与完整材质的 PS oracle 覆盖不能由空 cube fixture 推断。

## Overview 局部灯（LIGHT-020）

`EndfieldPunctualPublisher` 发布原12条灯身份、最终 linear RGB、NPR type、priority/相机距离排序、五条动画 follower；不创建12盏普通 URP 灯替代其消费者。生产传输使用 numeric NPR metadata，避免 GPU subnormal flush 破坏原 raw-bit type；CPU MPB raw-bit往返成功不代表 GPU 可保存 subnormal。

几何衰减、spot eligibility、source final color、排序与材质 binding 分别有受控证据。当前是 decoded full enumeration、32条稳定 slice，未恢复原 native candidate/camera culling、256/native runtime cap、XY/Z cluster列表。灯排序不能改变 shadow slice 身份。

原 shadowed Rim 位于 slice3（source797695907945884619，record944）及 slice11（source-2483292658131555381，record945）。真实逐灯遮挡由 CharacterShadow feature 发布；关闭投射时仍以有效 white visibility 保持灯光，不删除灯或把 requiresShadow 改假。

来源：[PunctualNativeAudit](../Archive/2026-11/PunctualNativeAudit.md)、[PunctualOrderingNativeAudit](../Archive/2026-11/PunctualOrderingNativeAudit.md)、[PunctualColorNativeAudit](../Archive/2026-11/PunctualColorNativeAudit.md)、[PunctualAttenuationNativeAudit](../Archive/2026-11/PunctualAttenuationNativeAudit.md)、[PunctualBindingNativeAudit](../Archive/2026-11/PunctualBindingNativeAudit.md)。数字断言验证各自算术/传输，不替代原同帧灯列表和图像。

## Rim 与遮挡（LIGHT-030）

CP8/9 AutoRim、Face CP14/15/16.z Rim 和 Overview NPR 逐灯 Rim 是不同来源。它们共享一些屏幕输入，但不能并成单个 Fresnel。CP8.rgb source-static0、CP14.rgb constructor fallback0 都不应触发删除消费者。

opaque screen R 是 producer 已施加一次 directional strength 的场景 visibility，原 Forward 再施加一次同 strength，然后 CP1.z；G 是 raw role visibility。HairT 则分别读取已 strengthened 的 scene/role RG，只有 R 再进 CP1.z。必须保留这些有证据的重复/分离步骤。

opaque Hair 的偏移深度操作需真实当前 camera depth，不能白图替代。缺必要资源只抑制对应贡献；API 的 valid 位、camera/frame、像素/eye/slice与生命周期是输入合同的一部分。

来源：[SecondarySpecularNativeAudit](../Archive/2026-11/SecondarySpecularNativeAudit.md)、[SourceShadowProducerAudit](../Archive/2026-11/SourceShadowProducerAudit.md)、[NativeCharacterShadowIntegration](../Archive/2026-11/NativeCharacterShadowIntegration.md)。旧文档“缺 producer”的历史结论不推翻新 live feature，同样新 feature 不追认旧 fixture 是实时验证。

## 后期（POST-001、002）

正式 `EndfieldDisplayRendererFeature` 消费 HDR camera color 和本地原 LUT，输出 display-linear，由 URP 末端编码一次。研究 `EncodedOutput` 需要 non-sRGB target，两条路径不能混用或二次编码。

原17级 R11 Bloom 与352研究图对各自冻结输入有 raw oracle；它们尚非正式连续场景的完整 post。当前正式选择 `CharInfo_Env`、exposure1及原暗角，equal-priority 环境候选 winner、live exposure 和同帧游戏 grading 仍开放。用户已将 LUT/Bloom 完整对齐放到靠后项，不通过抬曝光/饱和来遮掩表面或阴影缺陷。

来源：[LiveNativeDisplay](../Archive/2026-11/LiveNativeDisplay.md)、[NativeBloomDisplay](../Archive/2026-11/NativeBloomDisplay.md)、[NativeBloomChain](../Archive/2026-11/NativeBloomChain.md)、[NativePost352](../Archive/2026-11/NativePost352.md)。研究逐字节相同是该输入/格式/调度的结论，不自动说明其已进入正式 renderer。

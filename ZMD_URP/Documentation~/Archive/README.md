# ZMD_URP 历史归档

归档日期：2026-11-16。这里保存原单项报告、阶段目标和旧入口快照；正文时间与当时测试范围优先，文中的“当前”“待做”“通过”不代表今天的生产状态。

日常使用请返回[当前文档](../README.md)。需要查旧文件名、来源 commit 或 SHA256，使用[机器可读迁移目录](catalog.json)。

## 保留规则

- 原结论、失败过程、来源与 hash 不回写；本次只迁移相对导航链接。目录同时保存迁移前和迁移后的 SHA256。
- `retired=true` 表示原位置已退役；`false` 表示保留旧快照，原位置已改为持续维护指南。
- `originalTracked=false` 的四份 Shader 研究记录原先未提交，集中标为研究草稿；归档不提升其审核或验收等级。
- 检查命令：从仓库根运行 `python ZMD_URP/Tools~/documentation.py --check`。

## 材质与采样（18）

- [Cloth01SurfaceGeometry.md](2026-11/Cloth01SurfaceGeometry.md) — Cloth01 接缝与原始切线恢复
- [ColorTransportAudit.md](2026-11/ColorTransportAudit.md) — Captured material color transport audit
- [HairCoreNativeAudit.md](2026-11/HairCoreNativeAudit.md) — Native Hair normal and main-half cutpoints
- [LiveFrameInputAudit.md](2026-11/LiveFrameInputAudit.md) — 已有真实帧的输入核验
- [MaterialParityLedger.md](2026-11/MaterialParityLedger.md) — Endfield Material Parity Ledger
- [NativeForwardRasterParity.md](2026-11/NativeForwardRasterParity.md) — 原前向八 draw 的实际 Unity 对照
- [NativeMainCompositionAudit.md](2026-11/NativeMainCompositionAudit.md) — Native main-color composition audit
- [NativeNormalAudit.md](2026-11/NativeNormalAudit.md) — Native Body / Cloth / Face normal construction
- [NativeSurfaceMipBiasContract.md](2026-11/NativeSurfaceMipBiasContract.md) — 原生表面 mip-bias 输入与多 mip 验证
- [SkinNativeAudit.md](2026-11/SkinNativeAudit.md) — Native Skin material equation audit
- [SurfaceChannelCoverage.md](2026-11/SurfaceChannelCoverage.md) — 女管理员表面通道覆盖与验收边界
- [WholeBodyDxbcParityAudit.md](2026-11/WholeBodyDxbcParityAudit.md) — Whole original Body pixel-program parity audit
- [WholeBrowDxbcParityAudit.md](2026-11/WholeBrowDxbcParityAudit.md) — Whole original Brow pixel-program parity audit
- [WholeClothDxbcParityAudit.md](2026-11/WholeClothDxbcParityAudit.md) — Whole original Cloth pixel-program parity audit
- [WholeFaceDxbcParityAudit.md](2026-11/WholeFaceDxbcParityAudit.md) — Whole original Face pixel-program parity audit
- [WholeHairDxbcParityAudit.md](2026-11/WholeHairDxbcParityAudit.md) — Whole original Hair pixel-program parity audit
- [WholeHairTDxbcParityAudit.md](2026-11/WholeHairTDxbcParityAudit.md) — Whole original HairT pixel-program parity audit
- [WholeIrisDxbcParityAudit.md](2026-11/WholeIrisDxbcParityAudit.md) — Whole original Iris pixel-program parity audit

## 光照与环境（9）

- [EnvironmentNativeAudit.md](2026-11/EnvironmentNativeAudit.md) — Native Cloth environment reflection cut points
- [IlluminationIntegration.md](2026-11/IlluminationIntegration.md) — Character illumination integration — 2026-11-14
- [IlluminationNativeAudit.md](2026-11/IlluminationNativeAudit.md) — Native character illumination cut points
- [PunctualAttenuationNativeAudit.md](2026-11/PunctualAttenuationNativeAudit.md) — Native punctual packing and attenuation
- [PunctualBindingNativeAudit.md](2026-11/PunctualBindingNativeAudit.md) — Native punctual material binding contract
- [PunctualColorNativeAudit.md](2026-11/PunctualColorNativeAudit.md) — Native punctual source color and publication contract
- [PunctualNativeAudit.md](2026-11/PunctualNativeAudit.md) — Native additional-light material consumers
- [PunctualOrderingNativeAudit.md](2026-11/PunctualOrderingNativeAudit.md) — Native punctual ordering and CharInfo camera visibility
- [SecondarySpecularNativeAudit.md](2026-11/SecondarySpecularNativeAudit.md) — Native secondary AutoRim and Face rim consumers

## 阴影、AO、景深与专用 Feature（16）

- [CameraCapabilitiesIntegration.md](2026-11/CameraCapabilitiesIntegration.md) — Current-camera foot AO and depth of field
- [CapturedDepthOfField.md](2026-11/CapturedDepthOfField.md) — 061736 原景深程序与输入
- [CapturedMenuShadowAudit.md](2026-11/CapturedMenuShadowAudit.md) — 展示界面面罩投影：已捕获的场景阴影分支
- [HairTShadowInputsAudit.md](2026-11/HairTShadowInputsAudit.md) — HairT shadow cutpoints and Hair front/back factor
- [NativeCharacterShadowIntegration.md](2026-11/NativeCharacterShadowIntegration.md) — Current-camera role shadows and punctual Rim occlusion
- [NativeDepthOfFieldFeature.md](2026-11/NativeDepthOfFieldFeature.md) — 原景深可选 Renderer Feature
- [NativeGroundReceiver.md](2026-11/NativeGroundReceiver.md) — 原地板 ShadowReceiver 与 SH 遮蔽
- [NativeOverlayIntegration.md](2026-11/NativeOverlayIntegration.md) — Character Overlay integration
- [NativeRoleShadowFeature.md](2026-11/NativeRoleShadowFeature.md) — 可选原生角色阴影 Renderer Feature
- [NativeRoleShadowResolve.md](2026-11/NativeRoleShadowResolve.md) — 原生角色阴影 raw-G resolve
- [NativeVisibilitySH.md](2026-11/NativeVisibilitySH.md) — Native VisibilitySH: recovered producer and feature boundary
- [NativeVisibilitySHFeature.md](2026-11/NativeVisibilitySHFeature.md) — 原生 VisibilitySH 专用 Renderer Feature
- [NativeVisibilitySHRaster.md](2026-11/NativeVisibilitySHRaster.md) — Native VisibilitySH raster: calibrated state and exact Unity production gate
- [PunctualVisibilityFeature.md](2026-11/PunctualVisibilityFeature.md) — 正式逐灯 visibility 与 Hair Rim 深度
- [SourceShadowProducerAudit.md](2026-11/SourceShadowProducerAudit.md) — Original screen-shadow and character-atlas producer contract
- [StageFloorCastShadow.md](2026-11/StageFloorCastShadow.md) — Floor-only directional cast shadow

## 舞台、相机、动画与物理（16）

- [CapturedCameraAndRim.md](2026-11/CapturedCameraAndRim.md) — 061736机位与原Rim灯对照
- [CapturedMenuStage.md](2026-11/CapturedMenuStage.md) — 061736 展示界面原始舞台与材质消费者
- [Mc1PhysicsFix.md](2026-11/Mc1PhysicsFix.md) — 女管理员 MC1 头发与外套修复
- [NativeFloor87PhysicalParity.md](2026-11/NativeFloor87PhysicalParity.md) — Floor87 原始采样器 ABI 与物理格式对照
- [NativeFloorCameraTransport.md](2026-11/NativeFloorCameraTransport.md) — 原地板的相机传输边界
- [NativeMenuFloorConsumer.md](2026-11/NativeMenuFloorConsumer.md) — 原始角色展示地板 54 / 87 的独立入口
- [NativeMenuStageGeometry.md](2026-11/NativeMenuStageGeometry.md) — 原 CharInfo 舞台几何导入
- [NativeMenuWallConsumer.md](2026-11/NativeMenuWallConsumer.md) — 原始角色展示墙体的独立 GPU 入口
- [NativeSceneInputContract.md](2026-11/NativeSceneInputContract.md) — 原生角色场景输入合同：固定捕获姿态的逐位证据
- [NativeWallBloomStudy.md](2026-11/NativeWallBloomStudy.md) — 原墙面与角色的原352/Bloom组合预览
- [NativeWallFloorBasisStudy.md](2026-11/NativeWallFloorBasisStudy.md) — 正确捕获 basis 的角色界面组合
- [NativeWallPhysicalParity.md](2026-11/NativeWallPhysicalParity.md) — 原墙体顶点精度与生产 include 回归
- [NativeWallSceneStudy.md](2026-11/NativeWallSceneStudy.md) — 原角色 + 原墙体的独立场景研究入口
- [OriginalTangentsAndHairT.md](2026-11/OriginalTangentsAndHairT.md) — 原切线恢复、HairT 接槽与实际预览边界
- [SavedSkinningBindingNativeAudit.md](2026-11/SavedSkinningBindingNativeAudit.md) — Saved native skinning binding audit
- [SourceOverviewCameraAudit.md](2026-11/SourceOverviewCameraAudit.md) — Original Endminf CharInfo overview camera

## 后处理与显示（9）

- [LiveNativeDisplay.md](2026-11/LiveNativeDisplay.md) — 隔离预览的原304显示候选
- [LivePostBindings.md](2026-11/LivePostBindings.md) — Live post bindings observed in two EFMI captures
- [NativeBloom.md](2026-11/NativeBloom.md) — Native Bloom compute: historical isolated controls
- [NativeBloomChain.md](2026-11/NativeBloomChain.md) — Native Bloom: precise chain and display checkpoint
- [NativeBloomDisplay.md](2026-11/NativeBloomDisplay.md) — 当前角色画面的原352与Bloom预览
- [NativeDxbcPostReplayAudit.md](2026-11/NativeDxbcPostReplayAudit.md) — Original DXBC post replay audit — 2026-11-14
- [NativePost352.md](2026-11/NativePost352.md) — 原352 Bloom/暗角消费者的GPU对照
- [NativePostConsumerAudit.md](2026-11/NativePostConsumerAudit.md) — 原 Uber304 后处理消费者独立审计
- [OriginalPostInputAudit.md](2026-11/OriginalPostInputAudit.md) — Original CharInfo post-processing input audit

## 旧目标与阶段集成（5）

- [ActiveGoal.md](2026-11/ActiveGoal.md) — 本轮实施记录：独立查看器与长期材质资产体系
- [Capabilities-20261116.md](2026-11/Capabilities-20261116.md) — 历史能力集成目标与基线（2026-11-16）
- [FeatureIntegration.md](2026-11/FeatureIntegration.md) — 独立渲染扩展接入表
- [NativeAnimatedChainStatus.md](2026-11/NativeAnimatedChainStatus.md) — 原程序动态整链进度与验收边界
- [PackageREADME.md](2026-11/PackageREADME.md) — HoShader Endfield URP

## 来源与研究依据（4）

- [NativeProgramReflectionAudit.md](2026-11/NativeProgramReflectionAudit.md) — Exact native program and reflection linkage
- [Research.md](2026-11/Research.md) — 终末地角色材质研究记录
- [WarfarinStudioReference.md](2026-11/WarfarinStudioReference.md) — Warfarin Studio 实现对照
- [WholePsSnapshotAudit.md](2026-11/WholePsSnapshotAudit.md) — 同生产快照的完整 PS 受控回归审计（232 条）

## 未纳入上轮提交的研究记录（4）

- [Native2DSamplerAudit.md](2026-11/Native2DSamplerAudit.md) — 原 2D 采样器与当前材质资产审计
- [NativeVisorShadowCasterAudit.md](2026-11/NativeVisorShadowCasterAudit.md) — 面罩原始 ShadowCaster 静态证据审计
- [ShadowStripeAdapterAudit.md](2026-11/ShadowStripeAdapterAudit.md) — 面罩投影条纹与 URP shadow adapter 审计
- [WholeClothCubemapDxbcParityAudit.md](2026-11/WholeClothCubemapDxbcParityAudit.md) — Cloth 原始 Cubemap 消费端完整 PS 对照

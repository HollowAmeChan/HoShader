# 正式渲染链接入指南

更新：2026-11-24。本页描述当前生产链；旧阶段、受控 oracle 和方案调研见[历史归档](Archive/README.md)。
当前有效结果统一见[验收入口](../../ZMD_viewer/Documentation~/Validation.md)，
技术公式和证据边界见[技术审核总档案](MaterialTechnicalArchive.md)。

## 支持域与交付对象

只维护一套 `HoShader/Endfield/URP/Character` 材质，所需 Renderer Feature 直接依赖。
独立 `ZMD_viewer` 负责角色/动作目录与交互；raw-CB 原程序回放仅供研究，不是另一套交付材质。

当前主要验证环境是 Unity `6000.3.15f1`、URP `17.3.0`、D3D11 reversed-Z，
非 XR、非 MSAA、完整 viewport 的 base Game camera；各角色当前接入范围以验收入口为准。
Scene View、Inspector 材质小窗、D3D12、stacked camera 和其它未接入角色不由该结论自动覆盖。
资源缺失或身份不匹配按合同拒绝；不能删 guard 后宣称扩大支持域。

## 材质与运行时输入

| 输入 | 当前入口 | 必须保留的语义 |
| --- | --- | --- |
| 表面材质 | 同一 Character 的 Body / Cloth / Face / Hair / Eye / Overlay 家族 | 按原 keyword、render state、disabled pass 与 material instance 导入 |
| 贴图 | 本机原 payload / native asset、固定 slot 中控 | format、sRGB、mips、ST、sampler 分别核验；PNG 仅检查或显式兼容 |
| CP 与主光 | `EndfieldIlluminationProfile / Publisher` | source-static、constructor fallback、当前相机值分开；不是全部 live IV |
| Overview 局部灯 | `EndfieldPunctualPublisher` | 原始记录、最终线性颜色、跟随与排序证据；女管 live-sort 合同与赛希 7 灯静态捕获顺序适配分开，不复制角色常量 |
| 骨架参考帧 | Skin / Hair reference-frame publisher | 各 actor 原层级与 rootBone / renderer Transform 的独立映射；FBX mesh basis 与骨架 basis 分别证明 |
| 原生 mip bias | 独立 actor profile / camera API | 捕获 -1 不写 URP 全局量；HairLine 保持原无 bias 分支 |

通道和别名以[贴图注册表](TextureRegistry.md)为唯一维护源；
处理流程见[TextureWorkflow](TextureWorkflow.md)。固定 slot 有默认图不等于源 variant 启用该功能。
Face 使用当前原生 Skin / CP 消费者；历史 GooAngle 和无用适配参数已删除，历史证据只留归档。
赛希 Silk 干燥材质分支、各向异性和原可选遮罩已接入；天气字节、雨雪生产者仍需独立合同。

## 当前正式 Feature

| 内容 | 入口 / 消费者 | 当前边界 |
| --- | --- | --- |
| 不透明角色深度 | `EndfieldStageEffectsSetup.EnsureOpaqueCharacterDepth` | 只为可见 opaque Character 开 DepthOnly，不强制 HairT 写不透明深度 |
| Receiver | `EndfieldCharacterReceiver` | 当前 Unity 蒙皮 owner / geometric-normal adapter / depth / stencil；单 actor uint256，不能冒充原 mapped PreGB normal |
| 眼影 / 影卡 | `EndfieldCharacterOverlayRendererFeature` | 三材质、原乘法 / gray alpha / stencil、私有 DS 与影卡 PreDepth |
| Role / HairT | `EndfieldCharacterShadowRendererFeature` | 各 actor 原 atlas；opaque Gather16、Fur Role9、HairT与源Outline Role4分开，caster名单按角色审计 |
| Punctual / Rim | 同上 → 材质 32-slice visibility | 各 actor 原 tile、bias / fade / strength；女管 2 灯 / 16 caster，赛希 1 灯 / 11 caster |
| 秋栗原生描边 | 既有 Overlay Feature 的 ordered HairT99→Outline100 / `EndfieldOutlineNative` | 显式camera、Role4／Spot9、源palette／CP／有序灯／no-volume fog；其他opaque变体另验 |
| 地面投影 | `EndfieldStageShadowRendererFeature` → MenuFloor | 独立 live directional floor adapter，不等于原 role atlas |
| 脚边 AO | `EndfieldGroundContactOcclusionRendererFeature` | 10 个随骨胶囊、原 Log-SH / 105 AB，只收 MenuFloor 平面 |
| 透明衣摆深度 | `EndfieldTransparentDepthRendererFeature` | 正常透明颜色之后补 cloth02 深度；排除 HairT / Overlay |
| 原景深 | `EndfieldCameraNativeDepthOfFieldRendererFeature` | 当前 HDR / depth → 原 107–117 共 11 阶段 |
| 展示特效色彩（局部） | `EndfieldEffectRendererFeature / EndfieldEffectStage` | 五组精确 VFX 程序，独立 AfterDOF tag；材质输入和渲染测试不代替原调度、挂接和时钟合同 |
| 显示转换 | `EndfieldDisplayRendererFeature` | 原 304 消费者、本机 LUT → display-linear，URP 最终编码一次 |

本表描述职责，不规定完整 RenderPassEvent 顺序。修改调度必须核对生产代码及 RenderGraph access。
URP SSAO、旧 Gaussian DoF 与旧无遮挡 publisher 均不应覆盖当前链或重复叠加贡献。

## Receiver、Overlay 与阴影合同

Receiver 使用当前活动 opaque 几何及同一蒙皮／alpha。Eye的Draw Over Hair独立于Iris着色：`_PreZStencilRefOption` 按源36（Off）／52（On）写入，Overlay读mask20、原生描边读mask16；非Eye继续stencil4。当前24个Eye源材质均为52，包含Brow，不能只给Iris写bit16。原PreGB的mapped材质normal产品仍须另行恢复，不能把本geometric-normal adapter当成完整原GBuffer。
Overlay 使用当前 actor owner / depth / normal 与私有重建 DS，防止 PreDepth 污染共享产品。

| 原材质 | Gray-as-alpha | Stencil ref / readmask | PreDepth |
| --- | ---: | --- | --- |
| `M_eyewhiteshadow_common_01` | 1 | 4 / 20 Equal | 关 |
| 女管 `M_eyeshadow_common_03` / 赛希 `M_eyeshadow_common_04` | 1 | 20 / 20 Equal | 关 |
| `M_hairshadow_common_03` | 0 | 4 / 20 Equal | 开 |

RGB blend 是 Zero / SrcColor，alpha 是 One / One；不得改成普通 alpha-over。
原眼影一个 submesh 的第二 material slot 复用最后 submesh。隐藏面罩同时隐藏其影卡，保留双眼 Overlay。
当前前景 depth 拒绝与私有 DS 是显式集成，不表示原 full-frame 所有透明排序均已复原。

原 scene R 为 producer-strengthened visibility，opaque Forward 再施加 directional strength 后应用 CP1.z；
G 为 raw role visibility。HairT 独立 RG 两通道已 strengthened，只对 R 再应用 CP1.z。
两者均为当前片元整数 mip0 Load，不能互绑或改成普通双线性 visibility。

女管理员角色阴影保留 capture061736 的绝对 anchor(-300,300,-300)和原投影映射。
两个 punctual records944/945 对应稳定 slice3/11；每灯 8 caster，cloth02 明确排除。
当前几何随蒙皮变化，但投影仍是捕获静态矩阵；任意 actor / follower 大幅移动需要新的投影更新规则。
关闭 punctual cast 表示空 occluder set，仍发布有效 white visibility；不能删除原 Rim 灯掩盖错误。
展示页 forced scene R 是有来源的常量合同，不等于禁用面罩 caster 或把 role G 清白。
赛希另从本人的 capture2 恢复 role、Rim 与 source-to-preview 映射，使用一张显式捕获
Rim tile / 稳定 snapshot slice0；不复用上述女管的灯索引、slice 或姿态矩阵。
保存重开时还验证两条原始 `+Infinity` hard-cone 输入，仅在显式捕获适配模式下允许，
不将其静默替换成任意有限值。角色与相机切换后必须由本角色 publisher 重新发布。

## AO、景深与资源寿命

AO 从活动骨骼重建 10 胶囊，保留原 radius / height / intensity、导出 basis、SH LUT 和 AB 响应。
每胶囊 fullscreen 替代原 hull / stencil，仅对真实 MenuFloor 平面 ZTestEqual 乘法。
原 directional term 排除，以免与独立 floor cast 重复；不得据此宣称全场景 AO。

景深在 cloth02 补深度后、普通 URP post 前执行；dry menu 的 water depth 显式复用当前 depth。
每帧 temporal reset，motion 中性 / history 零是合法 reset 输入，不是已恢复原运动与历史。
尺寸向上 64 对齐后重采样，subject far-focus adapter 可关闭；这些不属于原分辨率像素等价。

每相机开始 / 结束清有效位；禁止跨 camera、frame、eye、slice 复用 screen 输入。
resize、profile 或 LUT 改变后的旧 whole-state 等 SRP end-context GPU 完成标记后释放。
完成请求失败时保留并报告资源，不以固定帧延迟代替 GPU 生命周期证明。

## 场景配置与复验

唯一原工程为仓库根 `Tests~/ZMD_viewer/UnityProject`，
正式场景为 `Assets/EndfieldPreview/EndministratorPreview.unity`。工程保存的 API 为 D3D11。
原 MenuFloor / MenuWall / GridFar 正式资源继续使用；旧 stage prefab 和旧环境绑定清理有独立证据。

从仓库根运行；同一工程须串行，先保存并关闭。`Configure` 固定写入
`TestResults/ViewerSetup/viewer-setup.json`，重跑前另存旧报告；`Capabilities` 使用新输出目录：

```powershell
& .\ZMD_viewer\Tools~\Viewer.ps1 -Action Configure
& .\ZMD_URP\Tools~\Preview.ps1 -Action Capabilities -CaptureOutput '<新的绝对输出目录>'
```

Configure 操作已保存原场景；旧 `Build` 仅为受限研究 bootstrap，不能用于重建另一套正式舞台。
完整构建和 Player 命令见[查看器指南](../../ZMD_viewer/Documentation~/Guide.md)与[当前验收](../../ZMD_viewer/Documentation~/Validation.md)。

v13 已完成 Build、Viewer、既有渲染 / MC1 回归，当前帧检查包含 AO10 / receiver1、
DoF11、Overlay3、role9 / punctual16 / 两盏解析灯，五种开关 A/B 均有可见贡献。
24 个动作来自 3 个基准和 21 个用户 FBX 派生；原生 VFS 的 28 个完整导出和 562 个中断文件可播仍为 0。
这些结果证明本轮集成，不替代同镜头 / 姿态 / 曝光的原游戏视觉验收。

## HoURP 桥接与后续边界

当前正式能力使用上面的专用生产链；以下仍是可选桥接，未因本地存在 Ho 实现而完成接入。

| 候选 | 已有 Ho 能力 / 合同 | 接入前要求 |
| --- | --- | --- |
| 通用材质数据 | OB / GB / SB / AC、Character capture | ZMD 输出真实 owner / normal / depth / coverage / surface 语义并验证蒙皮和裁剪 |
| 角色专化、屏幕描边 / Rim | CharacterSpecialization / GeometryData | 与当前材质 hull、原 Rim 分开 A/B；不能把已有消费者当 producer 已接入 |
| GTAO / SSGI / SSS | HoGTAO / HoSSGI / HoSubsurfaceScattering | 正确数据及历史 / 曝光 / profile，不重复相乘或合成；当前无默认依赖 |
| RTShadow / OIT / 平面反射 | HoRTShadow / WeightedOIT / PlanarReflection | 平台、owner-depth 关联、透明状态与原算法差异各自验收 |

Legacy `_ExternalSelfShadow / HairShadow / ScreenRim / GI` 默认权重为 0；
其纹理必须显式发布逐相机 valid，visibility 白为中性，光照 / GI 黑为中性。
它们不是 Ho 内部资源别名，不能将 raw RTShadow 纹理直接绑入而跳过 owner / depth 验证。
原生 opaque mask 与 HairT RG 继续遵循各自独立合同。

完整原 Bloom/352、环境 winner / live exposure、原动态投影与 history / motion、全部角色和动作行为仍开放。
MC1 需本地 SDK 严格补丁及 Y180 坐标适配；五组初始化不证明全时物理等价。
Inspector `onGuiExecuted=false`，Importer 故障注入未实跑，保留明确未执行状态。
新角色与场景扩展按[检查单](TechnicalAudit/06-ExpansionChecklist.md)登记，
来源和许可按[查看器指南](../../ZMD_viewer/Documentation~/Guide.md#来源与许可)维护。

# 几何、原舞台、动作与物理审核

## 原角色几何（GEOM-001）

真实角色为 `Assets/EndfieldLocal/Original/endminf.fbx`，材质与独立NativeTangents派生mesh保留各自来源。原切线、handedness、raw TBN、顶点颜色、submesh/material槽和disabled passes分别审计；不能在导入时RecalculateNormals/Tangents、weld、remesh后继续称原数据保真。

[OriginalTangentsAndHairT](../Archive/2026-11/OriginalTangentsAndHairT.md) 与 [Cloth01SurfaceGeometry](../Archive/2026-11/Cloth01SurfaceGeometry.md) 记录修正的实际范围。[NativeSceneInputContract](../Archive/2026-11/NativeSceneInputContract.md) 的原IA/VS StreamOutput、UnityMesh/CB/palette逐位结果只覆盖受控fixed pose，不证明所有动画双帧/PS/最终屏幕。

对动画拓展尤其注意原rootBone header与6组frame。模型导出rest frame并非MC1 baked frame；不能因为Animator看起来在动就认定所有参考向量正确。

## 原CharInfo舞台（STAGE-001、002、003）

| 节点/来源 | 已保存资源与用途 | 现状/限制 |
| --- | --- | --- |
| GeoSphere001 | 1028v/5400i、原TRS/bounds；正式墙MenuWall | 原BC7 T_D_CharWall、选中draw86色彩分支；普通URP相机适配 |
| CharFloorEffect | 4v/6i；正式地板MenuFloor | 原BC7 base与SDF、原tint/ST/常量；不自动包含全部原MRT/MV |
| ShadowPlane | 121v/600i原mesh已导入 | 未因存在该mesh认定原105/阴影组合全还原；正式独立floor cast/AO另有适配 |
| SphereOutside | 509v/2304i原mesh已导入 | 缺失外球材质MRO不补造，不把其禁用算完整舞台 |
| GridDeco/Far | 原S_GridFar/纹理，正式GridFar | 原draw102/VFXDsWrite色彩路径；COLOR缺失以白色明确适配，live stride-zero COLOR未捕获 |

原stage root(-300,300,-300)、mesh parent/child TRS/bounds与原资源hash保留。正式ordinary URP舞台使用sourceToPreview映射；不能把已含Y反射的原VP再反射一次。固定capture basis的whole native shader研究与正式可移动URP色彩消费者是两种验收域，原研究不是另一套要交付的材质。

来源：[CapturedMenuStage](../Archive/2026-11/CapturedMenuStage.md)、[NativeMenuStageGeometry](../Archive/2026-11/NativeMenuStageGeometry.md)、[NativeFloorCameraTransport](../Archive/2026-11/NativeFloorCameraTransport.md)、[NativeWallFloorBasisStudy](../Archive/2026-11/NativeWallFloorBasisStudy.md)、[NativeMenuFloorConsumer](../Archive/2026-11/NativeMenuFloorConsumer.md)、[NativeMenuWallConsumer](../Archive/2026-11/NativeMenuWallConsumer.md)。

2026-11-16 的正式场景已原地完全 unpack 一个旧 `EndfieldUIStage.fbx` 实例并纠正 root 语义名。Setup v3 保存重开后的 155 项依赖闭包中 `/MenuStage/` 命中为 0；随后旧 StudioReflection 的 RenderSettings / ReflectionProbe 精确绑定也已替换为原 CharInfo cube，并另有清理前后 / 重开的同相机对照。原 floor / wall mesh、OriginalStage 材质和 GridFar 来源继续保留，不因 unpack 或改名变成自有资产。当前摘要见[查看器指南](../../../ZMD_viewer/Documentation~/Guide.md#来源与许可)，各轮检查边界与 hash 保留在[历史来源审计](../../../ZMD_viewer/Documentation~/Archive/2026-11/ProvenanceAndStageAudit.md)。

## 相机与原动作（MOTION-001、002）

`EndfieldSourceOverviewCamera` 以原Overview rest camera、settled dolly、rest Composer target与aspect/FOV规则建立机位，zero-gyro是显式override。它不是原camera animation、brain/input transition完整复刻。查看器自由轨道、全身/头部检视属于附加设施，不应反写原机位证据。

当前 Viewer 目录有 24 条已验证动作：3 条既有基准加 21 条用户 FBX 派生。v13 Player 检查 24 / 24 的 played、finiteGeometry、correctState，每条采样 3 个 pose，并检查切换、暂停、seek、loop、speed 及实际按钮回调；这不是全部连续帧或原游戏完整动作行为的证明。原生 VFS 已完整导出 28 个，另有中断批次 562 个文件，但在当前 Unity 骨架上的可播数仍为 0，不并入 24。后续原生导出继续使用 `D:/ZMD_unpack` 的已验证工具，保留 build / clip identity、绑定、时长、loop 和未支持项；名称、metadata 或手动 SampleAnimation 不等于可用动作。

独立 `ZMD_viewer` 负责角色/动作 descriptor、搜索分类、播放控制、相机与部件交互；`ZMD_URP` 负责材质/Feature 输入。唯一工程为仓库根 `Tests~/ZMD_viewer/UnityProject`，真实模型、动作、纹理、导出中间物及工程输出均留在忽略目录。使用和来源见[查看器指南](../../../ZMD_viewer/Documentation~/Guide.md)，运行证据和历史截图诊断见[当前验收](../../../ZMD_viewer/Documentation~/Validation.md)。原 IK / LookAt / 状态机 / 表情 / 道具与事件没有由这 24 条骨骼动作自动恢复。

## 原展示特效序列（FX-001、MOTION-003，partial）

赛希四个 overview-start 原部件保留 111 节点、52 ParticleSystem、46 MeshRenderer、
67 原材质以及 CAB + PathID 身份；不把单帧显示的部件永久挂成常驻饰品。
原共用 EffectAnimation 为 204 binding / 260 标量通道，三次斜率、step、script
身份独立保留；39 binding 的 18 个未知 path hash 和两个 native post script
继续 withheld。四根现已注册到正式 Viewer 的 overview-start 动作，原状态触发、
空挂点、stationary、退出状态结束与 duration 6 秒仍分别保留来源；当前隔离动作
适配不等于原状态机或 actor 的 spawn-frame 坐标等价。

Unity 6000.3.15f1 的 typed-property 迁移实跑比较 24,477 个有效共享字段，差异 0；
仍缺 2,199 个源字段，不宣称 HGRP fork per-renderer lighting / outline 等价。
144 个 probe 中未绑定的 mesh / material 指针由后续身份工厂处理；它们不计作
probe 已恢复内容。VFXBaseV2 五个精确捕获变体现已覆盖 67 / 67 材质与 71 张
实际消费原纹理。共享 Shader 现已补入 Sample3、polar0 / polar0123、第二扰动、
soft intersection、Fresnel、vertex offset 及无共享采样的纯参数 dissolve；
Sample1 Weight1 按原第二扰动表达式执行。只有实际消费的未支持活跃分支才拒绝，
不因未采样变体中残留的 `_UseDisturb2` 数值关掉材质；polar 的活跃 ScreenUV 仍拒绝。
Shader 色彩曲线保留 source gamma/HDR 插值后再转换，不在线性 key 上近似。
独立原 PS DXBC 与 production Core 的 24 组受控 GPU 数值对照全部通过，
最大绝对误差 `9.536743e-7`；合成单 mip 测试不替代原整景、蒙皮或采样链验收。

女管理员精确八根直接引用的 68 材质中，58 份 VFXBaseV2 已建立 12 组原程序合同；
7 份 LitEffect 已完成独立 surface/parallax/emissive 五 MRT 原 PS 对照，3 份
VFXRefract 继续 withheld。LitEffect 对照的 `liteffect-surface-oracle-v1/results.json`
包含 144 / 144 case、720 / 720 MRT 通过；它不等于生产材质接入、原 deferred
lighting、VAT 顶点动画或整景验收。其绑定合同另明确记录 337 / 393 的隐式
Emissive Fresnel cbuffer 字段没有序列化材质属性，不能伪造为 UI 参数。`oracle-v6-run1/results.json` 的
83 个受控 GPU case 使用未修改原 PS DXBC 对照实际 production Core，覆盖这 58 份
VFX 材质，最大绝对误差 `0.000126391649`，全部低于既定逐分量门槛
`3e-4 + 3e-5 * abs(native)`。输入是合成单 mip 浮点纹理和受控常量，原 UV 使用
精确 VS 表达式；不验证原几何、authored mip 过滤、blend / depth write、时序或整帧。
`vertex-offset-gpu-v6-run1/results.json` 另有 24 / 24 位移 case 通过，最大绝对误差
`1.788139343e-7`；其范围是 native2202 反编译位移表达式与生产 vertex function
以受控 PS 函数执行的比较，不是未修改原 VS 的完整几何对照。两份报告均位于
`D:/ZMD_unpack/work/viewer_endminf_20261116/material-shader-audit-20261116`，
production Core SHA256 为 `1CE8FC4B8649E354F294B0C180653A72CB8DB42EB8B67A0F3C979F13D89FC19A`。

原资源、本地 partial prefab 和报告只留忽略工程；UPM 保留导入 / 复现代码。
临时 `M*C` 包装层下的 `Effects3` 源空间预览已实际通过 Shader 编译、有限
HDR / 位置、当前相机 Feature 开关和独立粒子色彩 A/B：1 / 3 秒可绘制粒子
125 / 126，隔离卡片后的改变像素 14,993 / 49,223。98 个 Renderer 启用；
当时只发布四个本地 partial prefab / clip；后续正式安装已注册四个动作 cue。
67 材质移植不能当作 67 材质均有当前帧贡献。`Effects4` 九点逐材质开关曾有
5 / 6 新材质非零；后续 `Effects5b` 补采短窗，六份均有独立非零时刻，native2182
在 3.666667 / 3.8 秒的 `_TintColorAlpha` 窗口内实际贡献已经验证。

正式 `EffectsPlaybackV6b` 保存场景检查通过，13 组精确组合的双 pass 共 26 次
同步编译通过；beforeDoF 与 afterDoF 仍共用一个 Shader / 材质合同，依据原
`_RenderTransparentAfterDOF` 互斥路由，在 native DoF 前后各绘制一次对应列表。
合成 beforeDoF 与原 afterDoF 的开关对照分别改变 40,415 / 32,715 像素，
双阶段不重复绘制和错误阶段关闭均为零差异。soft intersection 显式声明 resolved
scene depth 读取；live depth attachment 的测试 / 写入与 resolved depth 的后续同步
仍需独立审核，不能据色彩 stage 检查宣称原深度写链已恢复。

独立 `EffectPlayerV6b` 使用工程保存的 D3D11，487 个自然帧中 448 帧有粒子，
循环、暂停、回拖、动作和角色切换清理通过；五个时刻的粒子为
`128/146/142/3/0`，Transform / UV / 透明度原值门禁通过，运行时错误 0。
此结果只证明正常 Viewer 的赛希隔离动作适配与可见贡献。女管理员尚未完成正式
特效安装和多时刻渲染验收；完整源序列、挂接、时钟相位、MV / responsive 与
同游戏画面等价均不因此成立。详细命令和最新结果集中在[动作工作流](../../../ZMD_viewer/Documentation~/AnimationWorkflow.md#展示特效序列与原生粒子)。

## MC1（PHYS-001）

女管使用原MC1结构，不把本机MC2 API/序列化套用。已修复native baked basis到FBX rest basis的Y180变换：点/方向(-x,y,-z)、四元数(-qx,qy,-qz,qw)，同时处理烘焙rest position/rotation、Composite/Line frame、host与capsule端点。仅改派生asset，原数据与非空间字段保留。

Coat70槽的null38是unused Invalid selection；44真实粒子不引用它。局部MC1 SDK补丁严格接受这一个已验证case并保留槽/原hash，不是“SDK unchanged”。五组Coat/Hat/Ribbon/Ribbon2/SideHair真实粒子44/4/10/6/35，均有自然play solver/offset/骨回写与Player初始化证据。

原SDK、付费源码、派生游戏数据不随UPM分发；MC1 opt-in要求坐标adapter ID和证据，重新导入raw会关闭。不能因初始成功或一段正面Overview动画宣称原游戏所有摆幅一致。其它动作、侧后机位、poseBlend/close threshold、连续碰撞与原游戏同相位物理仍开放；本轮用户把物理精调放后。

详见 [Mc1PhysicsFix](../Archive/2026-11/Mc1PhysicsFix.md)。未来动作切换还需检查姿态跳变后的solver reset/预热，不靠重烘焙或削弱全部系数掩盖坐标错误。

# 几何、原舞台、动作与物理审核

## 原角色几何（GEOM-001）

真实角色为 `Assets/EndfieldLocal/Original/endminf.fbx`，材质与独立NativeTangents派生mesh保留各自来源。原切线、handedness、raw TBN、顶点颜色、submesh/material槽和disabled passes分别审计；不能在导入时RecalculateNormals/Tangents、weld、remesh后继续称原数据保真。

[OriginalTangentsAndHairT](../OriginalTangentsAndHairT.md) 与 [Cloth01SurfaceGeometry](../Cloth01SurfaceGeometry.md) 记录修正的实际范围。[NativeSceneInputContract](../NativeSceneInputContract.md) 的原IA/VS StreamOutput、UnityMesh/CB/palette逐位结果只覆盖受控fixed pose，不证明所有动画双帧/PS/最终屏幕。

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

来源：[CapturedMenuStage](../CapturedMenuStage.md)、[NativeMenuStageGeometry](../NativeMenuStageGeometry.md)、[NativeFloorCameraTransport](../NativeFloorCameraTransport.md)、[NativeWallFloorBasisStudy](../NativeWallFloorBasisStudy.md)、[NativeMenuFloorConsumer](../NativeMenuFloorConsumer.md)、[NativeMenuWallConsumer](../NativeMenuWallConsumer.md)。

2026-11-16迁移前只读检查发现：正式scene已经引用原floor/wall mesh与OriginalStage材料、GridFar，但floor/wall层级仍来自旧 `EndfieldUIStage.fbx` prefab；root也仍有“新杨XIYAG source”旧名。原mesh override不等于删除该prefab依赖。应对stage prefab原地完全unpack、核验引用/对象状态和画面后再移除旧资源依赖，保留历史归档。具体处理结果由主线写入[查看器来源审计](../../../ZMD_viewer/Documentation~/ProvenanceAndStageAudit.md)。

## 相机与原动作（MOTION-001、002）

`EndfieldSourceOverviewCamera` 以原Overview rest camera、settled dolly、rest Composer target与aspect/FOV规则建立机位，zero-gyro是显式override。它不是原camera animation、brain/input transition完整复刻。查看器自由轨道、全身/头部检视属于附加设施，不应反写原机位证据。

已有自然Animator播放Overview loop，早期三段clip是基线。新的动作目录应由 `D:/ZMD_unpack` 已验证工具从原bundle导出，保留build/clip identity、骨骼绑定、时长、loop/classification与未支持绑定。原名相似不代表可用；不能用空curve、仅metadata、bind失败或手动SampleAnimation冒充真实自然预览。

独立 `ZMD_viewer` 负责角色/动作descriptor、搜索分类、播放控制、相机与部件交互；`ZMD_URP`负责材质/feature输入，不增加查看器UI依赖。真实模型/动作/纹理、动画导出中间物与测试工程全部留在忽略目录。新动作数量和验收见查看器的 `AnimationWorkflow.md` 与新运行报告，不在本历史基线中预先写成成功。

## MC1（PHYS-001）

女管使用原MC1结构，不把本机MC2 API/序列化套用。已修复native baked basis到FBX rest basis的Y180变换：点/方向(-x,y,-z)、四元数(-qx,qy,-qz,qw)，同时处理烘焙rest position/rotation、Composite/Line frame、host与capsule端点。仅改派生asset，原数据与非空间字段保留。

Coat70槽的null38是unused Invalid selection；44真实粒子不引用它。局部MC1 SDK补丁严格接受这一个已验证case并保留槽/原hash，不是“SDK unchanged”。五组Coat/Hat/Ribbon/Ribbon2/SideHair真实粒子44/4/10/6/35，均有自然play solver/offset/骨回写与Player初始化证据。

原SDK、付费源码、派生游戏数据不随UPM分发；MC1 opt-in要求坐标adapter ID和证据，重新导入raw会关闭。不能因初始成功或一段正面Overview动画宣称原游戏所有摆幅一致。其它动作、侧后机位、poseBlend/close threshold、连续碰撞与原游戏同相位物理仍开放；本轮用户把物理精调放后。

详见 [Mc1PhysicsFix](../Mc1PhysicsFix.md)。未来动作切换还需检查姿态跳变后的solver reset/预热，不靠重烘焙或削弱全部系数掩盖坐标错误。

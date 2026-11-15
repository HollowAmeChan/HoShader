# 新角色与后续场景扩充流程

本检查单使注册表与查看器可以长期扩展，不承诺现有女管专用合同自动适用于所有角色。每个新角色新增自己的闭包/descriptor，复用已验证的生产材质和Feature；无证据时不复制女管CP、capsule、caster exclusions或MC1设置。

## 1. 身份与本地资源闭包

- 记录游戏build、角色ID/uimodel prefab、mesh/skin/skeleton、material、动画controller/clip与每个资源的原路径/ID/hash。
- 先用 `D:/ZMD_unpack` 现有验证工具；不能把bundle metadata-only、PNG检查副本或名称猜测当完整导出。
- 原模型、贴图、动作、capture、付费SDK留Git忽略目录；UPM只提供实现、schema、registry、文档与可再现工具。
- 对未解析PPtr/未知shader variant/缺资源输出明确失败或unsupported，不能静默绑女管资源。

## 2. 贴图与材质登记

- 扩展同一Texture注册表的固定slot/variant row；记录原property alias→固定slot、RGBA语义、采样器、format/sRGB/mips/ST和真keyword。
- 保留原BC/float payload与authored mips；decode仅供检查。需要派生/兼容图时保存其转换ID、原/派生hash与消费者。
- 按renderer material instance核对所有enabled/disabled slot、额外material复用最后submesh、queue、ZTest/ZWrite/Blend/Cull/stencil/disabled passes。
- 没有贴图的variant不得因为固定slot有默认图而被错误启用；材质UI只显示输入，不自行修复原状态。

## 3. 几何、变形与运行时参考帧

- 验证原rest、FBX导出basis、原tangent/normal/color/UV/submesh/bindpose/bone索引，避免Recalculate影响原表面。
- 建立每renderer rootBone/native palette frame映射；不能给所有对象共用head/root transform。
- 动作必须有可绑定曲线、原时长/loop来源和真实自然Animator/Playable播放；检查根位移、模型越界、非有限顶点、缺骨与重置后状态。
- 道具、face atlas/BlendShape、IK/约束、VFX事件、镜头轨道与MC1分开列为行为，不把“只有骨骼clip”称完整游戏动作。

## 4. 灯与Feature适配合同

- 为新actor登记CP来源/constructor fallback、Overview灯身份/follower/优先级、原环境cube与LUT；区分source-static和live。
- 查明caster/receiver/owner分类、CMM、Overlay材质/Stencil、HairT独立RG；不复制女管cloth02排除策略。
- 为AO取得真实capsule骨骼/尺寸/原LUT/receiver域；为阴影取得对应原矩阵更新规则；为DoF取得profile和输入域。
- 缺active 3D scattering、depth、role或shadow projection时按合同拒绝/禁用对应贡献，UI明确提示，不绑white depth伪造。
- 原先只支持单actor、base Game相机、D3D11的路径在扩大支持域时增加多actor/相机隔离与GPU寿命案例。

## 5. 分层验证

1. 资源字节/布局与saved-asset重载；保留材料文件hash。
2. 所选variant的核心、生产caller、原完整PS或原compute oracle；输入/expected/容差冻结，并有负例。
3. 活动相机/当前帧真正生产与消费；逐项feature A/B，确认只有预期贡献区变化。
4. 至少全身与脸、正侧背、两个自然动画时刻；动作切换/暂停/seek/loop/speed后输入跟随正确。
5. 唯一原工程保存重开、普通默认API启动、Player；不以force-d3d11掩盖设置问题。
6. 可获得时与用户捕获的同镜头/姿态/曝光游戏图比较，记录尚未一致的具体区域/来源；不发布抽象“百分之百”。

## 6. 归档与变更

新技术先分到既有 `SURF/LIGHT/PIPE/GEOM/STAGE/MOTION/PHYS/POST` ID；已有技术增加variant/角色覆盖，避免重复写另一套公式。每条新增记录应有代码入口、原证据、当前生产路径、适配、S/R/A/I/P/V结论、未知项及下一条最小实验。

未来逆向场景时优先扩Texture注册表和STAGE/环境类别；不把角色专用normal/owner、平面AO或静态捕获阴影直接推广到整个场景。重跑输出写新目录，原失败/旧证据留存；source hash变化后必须声明哪些旧报告仍只属于旧快照。

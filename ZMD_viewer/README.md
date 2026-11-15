# HoShader Endfield Viewer

独立 UPM：`com.hoshader.zmd-viewer`。材质与专用 Renderer Feature 统一依赖
`com.hoshader.zmd-urp`，不维护第二套材质。Unity **6000.3.15f1**。

## 唯一预览工程

唯一原工程已完整移动到 `D:\Unity_Fork\HoShader\Tests~\ZMD_viewer\UnityProject`
（相对 HoShader 仓库为 `Tests~/ZMD_viewer/UnityProject`），不是复制工程。
该目录位于两个 UPM 包之外，并被 Git 忽略。游戏模型、贴图、动作、MC1 SDK、
输出图片与 Player 均不随 UPM 发布。打开工程时选择上述 `UnityProject`。

工程不能嵌套在它通过本地依赖引用的 `ZMD_viewer` 包内，否则 Unity 的包虚拟路径
会遮蔽工程实体资源；旧的包内 `ZMD_viewer/Tests~/UnityProject` 已移除。
本包 `Tests~/Editor` 与 `Tests~/Runtime` 继续只存可复用测试源码，不存工程副本。

保存场景：`Assets/EndfieldPreview/EndministratorPreview.unity`。
编辑状态保留真实 Game 相机材质预览，**进入 Play 模式**使用新查看器交互。
Windows 使用工程中持久化的 D3D11，不能把强制 API 的专项测试当普通启动证明。

## 操作

| 操作 | 输入 |
| --- | --- |
| 动作筛选 | 搜索框支持显示名及完整原动作名；Category 分类 |
| 播放 / 暂停 | 底部按钮、Space |
| 逐帧 | 底部 Frame 按钮、左右箭头；按动作实际 frame rate |
| 定位 / 速率 / 循环 | 时间轴、0.25–2 倍速、Loop |
| 检查相机 | 鼠标右键旋转、滚轮缩放；设置中的 Full / Portrait / Face |
| 恢复原菜单相机 | F、Reset camera |
| 锁定相机 / 隐藏界面 | C / H；Tab 保留为界面焦点导航 |
| 面罩与功能对照 | Settings；功能对照只影响运行期，不改材质文件 |

参考 Warfarin Studio 的交互组织，界面在 Unity UI Toolkit 独立实现。
来源与许可边界见 [来源/舞台审计](Documentation~/ProvenanceAndStageAudit.md)。

## 数据与扩展

- `EndfieldCharacterDefinition`：角色身份、证据、身高、已验证动作元数据。
- `EndfieldMotionEntry`：稳定 ID、显示名、分类、原始来源、绑定状态、clip、loop。
- `EndfieldViewerCharacter`：将定义绑定到场景中实际 actor、Animator、相机适配器。
- `EndfieldViewerController`：统一播放与相机交互；只允许绑定已验证动作。
- `Editor/EndfieldMotionImporter`：调用本地已验证 rest-delta 适配器；源/目标骨架
  的坐标不一致时不会直接复制局部 TRS。详见 [动画流程](Documentation~/AnimationWorkflow.md)。

新角色必须先有独立审核的材质、骨架、动作和 camera/feature 输入。注册一个名字或
复用女管常量不构成角色支持。参见 Shader 包的
[新角色扩充清单](../ZMD_URP/Documentation~/TechnicalAudit/06-ExpansionChecklist.md)。

贴图由唯一的 [固定槽注册表](../ZMD_URP/Documentation~/TextureRegistry.md) 管理，
压缩与导入见 [贴图流程](../ZMD_URP/Documentation~/TextureWorkflow.md)，
整体技术见 [审核总档案](../ZMD_URP/Documentation~/MaterialTechnicalArchive.md)。

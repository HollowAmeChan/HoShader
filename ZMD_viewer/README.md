# HoShader Endfield Viewer

独立 UPM：`com.hoshader.zmd-viewer`。提供角色目录、动作播放和检查交互，
依赖 `com.hoshader.zmd-urp` 的唯一材质与 Renderer Feature。Unity **6000.3.15f1**。

## 打开预览

唯一原工程：`D:/Unity_Fork/HoShader/Tests~/ZMD_viewer/UnityProject`。
它位于两个 UPM 包之外；不要在包内重建工程或建立工程副本。
打开 `Assets/EndfieldPreview/EndministratorPreview.unity`，进入 **Play** 使用查看器。
工程保存的 Windows 图形 API 为 **D3D11**。

```powershell
& 'D:/Unity_Fork/HoShader/ZMD_viewer/Tools~/Viewer.ps1' -Action Open
```

模型、贴图、派生动作、MC1 SDK 和验证输出留在本地忽略目录，不随 UPM 分发。
包边界、角色注册与来源见[使用与扩展](Documentation~/Guide.md)。

## 操作

| 操作 | 输入 |
| --- | --- |
| 切换角色 | 左侧 Character；各角色保留自己的动作、时间、播放状态和相机 |
| 动作筛选 | 搜索显示名或完整原动作名；Category 分类 |
| 播放 / 暂停 | 底部按钮、Space |
| 逐帧 | Frame 按钮、左右箭头；使用动作实际 frame rate |
| 时间 / 速率 / 循环 | 时间轴、0.25–2 倍速、Loop |
| 相机 | 右键旋转、滚轮缩放；Settings 中 Full / Portrait / Face |
| 恢复启动相机 | F、Reset camera；保留当前 viewport 比例 |
| 锁定相机 / 隐藏 UI | C / H；Tab 用于界面焦点导航 |
| 面罩与功能对照 | Settings；对照只影响运行期 |

输入文本时暂停快捷键响应；按钮、滑块或下拉框聚焦时，Space 和方向键交由控件导航。

## 当前状态与文档

2026-11-17：唯一场景已注册女管理员、赛希、莱万汀和伊冯。女管理员与赛希各有
**24 个已发布动作**，莱万汀有 23 个，伊冯有 19 个；四者都通过了实际 Character
材质渲染与动作姿态变化检查。女管理员沿用历史 FBX 派生动作；赛希使用当前 build
原生 VFS 动作，具有独立的骨架转换、材质、机位、灯光、AO、景深与阴影输入。
莱万汀和伊冯是 `materialPreviewOnly` 本体预览，原生捕获 Feature 合同仍单独保留。
检查范围和最新运行结果见验收页。

赛希的四组展示特效已进入原始组件、曲线与材质的局部恢复，提供独立验证工厂。
女管理员的 `overview_03` / `overview_04` 已由正式 Viewer 安装器接入同一动作的
互斥 FX 变体，并在 UI 中提供 `FX Variant` 与 `Character FX` 开关。尚未证实的挂接、
时钟、完整序列和其他状态不会自动加入正常动作；特效实际覆盖见动画流程。
角色接入不代表原游戏逐像素还原、全时物理或所有角色已经完成。

- [使用与扩展](Documentation~/Guide.md)：职责、接入合同、舞台与许可边界。
- [动画流程](Documentation~/AnimationWorkflow.md)：导出、转换、验证和发布。
- [当前验收](Documentation~/Validation.md)：有效证据、复现 CLI 与未执行项。
- Shader 包：[贴图注册表](../ZMD_URP/Documentation~/TextureRegistry.md)、
  [贴图流程](../ZMD_URP/Documentation~/TextureWorkflow.md)、
  [技术总档案](../ZMD_URP/Documentation~/MaterialTechnicalArchive.md)。
- 历史过程：[2026-11 交付记录](Documentation~/Archive/2026-11/DeliveryValidation.md)。

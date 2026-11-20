# 锁暝 Viewer Runtime

`WuwaViewerController` 位于 `HoShader.WUWA.Viewer` 命名空间。将此目录复制到本机测试工程的 `Assets/WuwaPreview/Runtime`，挂载脚本并绑定 `actor`、`animator`、`skinnedRenderer`、`previewCamera`、21 个 `motions`。原 AnimatorController 必须包含 `Base Layer.Stand1`，且使用已映射骨骼路径和 morph 曲线的 `.anim`。

`UIDocument` 使用 `PanelSettings`（建议 1920×1080 / ScaleWithScreenSize）和 `WuwaViewer.tss`；将 `UI/WuwaViewer.uss` 赋给 `styleSheet`，中文字体赋给 `interfaceFont`。所有源模型、纹理、字体和场景只存在本机忽略工程。

动作使用运行时 `AnimatorOverrideController` 与 `Animator.Play`，保留 Generic 骨骼和 morph 曲线；切换动作会 Rebind 清除前一个动作遗留的 morph。调试材质均为运行时副本，保持 canonical 网格及其 7 个 submesh 不变。

交互：右键或左键环绕、中键平移、滚轮缩放、F/R 重置镜头、Space 播放/暂停、左右键逐帧、H 隐藏 UI。指针位于 UI 时不操作相机；UI 控件获得焦点时不抢 Space/方向键。

供验收调用的 API：`SelectMotion`、`SetPlaying`、`SetLoop`、`SetSpeed`、`SeekNormalized`、`StepFrame`、`SetDebugView`、`SetMaterialSelection`、`SetFieldOfView`、`FrameFullBody`、`FrameHalfBody`、`FrameFace`、`ResetCamera`、`SetInterfaceVisible`。材质选择 `-1` 为全部，`0..6` 为 Bangs/Hair/Face/Up/Down/Cloth/Eye。诊断模式 `9/10` 只应用于 Up/Down/Cloth，其余目标保持底色并显示提示。

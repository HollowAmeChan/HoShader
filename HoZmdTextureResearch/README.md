# HoShader ZMD Texture Research

独立 UPM：com.hoshader.zmd-texture-research。Unity 6000.3 / URP 17.3.0。

这个包用于把终末地服装渲染中的可迁移机制拆出来，在隔离 Shader 与材质预览场景中逐项对照。它只依赖 URP，不依赖正式 ZMD_URP 材质包或角色 ZMD_viewer，以便测试时不借用原角色材质实现。

当前包是研究文档与 UPM 元数据骨架。专用 Shader、无游戏资产的 Fabric Lab 样例场景和测试尚未加入；样例完成后会通过 Package Manager 的 Samples 注册。原游戏贴图、裁图、模型与捕获数据不会进入公开/可分发包。

在 Unity Package Manager 中选择 Add package from disk，然后选择本目录的 package.json。当前阶段可安装以检查包元数据和研究文档；完成 Samples 后，将其导入到现有唯一 Viewer 测试工程中的独立研究场景，不另建 Unity 工程副本。

- [研究文档入口](Documentation~/README.md)
- [当前技术结论](Documentation~/04-EvidenceLedger.md)
- [HoShader ZMD URP](../ZMD_URP/README.md)
- [HoShader ZMD Viewer](../ZMD_viewer/README.md)

研究流程依然处于审阅阶段。Shader、材质、场景与原创可复用贴图素材的生产工作，待用户审阅方案后再进入目标模式推进。

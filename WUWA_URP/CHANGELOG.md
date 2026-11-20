# Changelog

## [0.2.0] - 2026-11-21

- 接入锁暝 Body、Hair/Bangs、Face、Eye 的原生 dry material 分支和 draw197 toon-12 Forward consumer。
- 增加 WWMI fullbody/closeup 静态姿态导入、精确相机参考和 native constant buffer binder。
- 将文档整理为流水线、材质、路线、TechnicalAudit 与带 SHA256 目录的历史归档。
- AO、shadow atlas、screen-rim、SSR、exposure 和 active effects 保留为后续阶段，不宣称整帧一致。

## [0.1.0] - 2026-11-20

- 建立面向标准 Unity 6.3 / URP 17.3.0 的 UPM 骨架。
- 规划 Runtime、Editor、包外验证工程及本地逆向工作区。
- 建立静态资源、WWMI 帧与 ShaderMap 的证据关联约定。
- 完成锁暝静态资产与 WWMI 主网格、纹理、shader 身份交叉验证。
- 实际启动标准 Unity 6000.3.15f1 并解析官方 URP 17.3.0。
- 加入表面输入诊断 Shader，以及原 Body 法线/区域解码和 GBuffer 编码局部函数。
- 最终光照、阴影、描边和整帧合成仍待还原。
- 包外独立 Viewer 加入 21 动作、时间轴、相机与按材质输入调试，并完成 Player 运行验证。

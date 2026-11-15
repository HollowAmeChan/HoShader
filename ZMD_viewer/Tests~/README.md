# 本地查看器验证

唯一原工程：`D:/Unity_Fork/HoShader/Tests~/ZMD_viewer/UnityProject`。
使用 Unity `6000.3.15f1` 与工程保存的 D3D11。
工程位于两个 UPM 根之外；不要在此目录重建工程或另建副本。

本目录仅维护 `Editor` / `Runtime` 可复用测试源码；
`Tools~/Viewer.ps1` 将其同步到唯一工程后执行。
游戏资源、派生动作、MC1 SDK、捕获、Player 和报告均在本地忽略目录，
不随 UPM 分发；Unity 加载包时跳过 `Tests~`。

当前证据、复现 CLI 与未执行项见 [Validation](../Documentation~/Validation.md)。
历史 Shader 研究 fixtures 留在仓库 `Tests~/ZMD_URP`，不是另一份工程。
验证通过 CLI/API 串行执行；不接管桌面，不操作游戏。
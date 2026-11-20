# Runtime

本目录为后续实现保留：

- `Shaders/Character/Includes`：角色入口 Shader 与经证据确认的共享 HLSL。
- `Rendering`：使用标准 URP 公开接口的可选渲染扩展。
- `Materials`：后续自有默认材质与配置，不放解包得到的游戏资产。

当前没有运行时代码。增加首个 C# 组件时再建立明确的 Runtime asmdef；
不使用空组件或占位 Shader 表示已经支持鸣潮材质。

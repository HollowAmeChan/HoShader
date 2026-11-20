# Runtime

当前仅保留目录，没有运行时代码或 Shader。首次添加 C# 时再创建适当的 Runtime
asmdef；不为空目录声明程序集。

- `Shaders/Character`：有证据支撑的角色材质与 pass 入口。
- `Shaders/Character/Includes`：通道解码、表面、光照和 pass 共用 HLSL。
- `Rendering`：仅当材质无法表达所需 RT/顺序时，使用公开 URP 扩展点。
- `Materials`：自有默认配置，确认输入合同后再创建。

详细职责见 [Architecture](../Documentation~/Architecture.md)。

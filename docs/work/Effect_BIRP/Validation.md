# Effect BIRP 验证

[功能手册](../../../Effect_BIRP/Documentation~/index.md) · [验证代码](../../../Effect_BIRP/Validation/Editor/EffectBIRPValidation.cs)

`Validation/Editor/EffectBIRPValidation.cs` 提供 Unity batchmode GPU 检查入口 `EffectBIRPValidation.Run`。
使用隔离的验证工程，入口会替换场景并退出 Editor，请勿在正在编辑的工程中执行。

覆盖五层/八种采样、独立 UV、每层 HSV 的 HDR 保留及混合前独立调色、16 种层组合及 MatCap/Rim 四种组合的 pass warmup、24 种混合的有限值及部分数值、
透明/镂空/预乘、亮面与三阶分区、阴影强度、AO、真实 Directional ShadowCaster、投射开关、
贴花范围、遮罩反转、MatCap 坐标/滚转/mip 模糊、Rim 菲涅尔/受光背光方向、两项的遮罩/透明度/阴影/光照、双圈模板及零厚度删除。
用环境变量 `HO_EFFECT_VALIDATION_OUTPUT` 指定测试图像和报告的输出目录。

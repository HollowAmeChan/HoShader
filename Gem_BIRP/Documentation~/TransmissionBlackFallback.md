# 透明宝石防黑与折射回退

本文记录 `Crystal Gem Transparent` 对“透射内部发黑”的问题分类、当前实现和后续演进边界。目标是适配 Unity Built-in Render Pipeline 与 VRC PC：优先稳定、可调和单独展示好看，不把基础材质变成昂贵的实时光线追踪器。

## 问题分类

内部黑色不能统一当成吸收处理，至少需要区分四种来源：

1. GrabPass 只能看到当前物体绘制前的帧缓冲，不包含宝石自身出口面，也没有深度有效性。
2. 屏幕偏移靠近视口边缘时可能没有可用样本；简单 Clamp 只会重复边缘像素。
3. 单面着色没有真实出口交点与出口法线；`Cull Off` 只改变栅格化，不会补全第二界面。
4. 从高 IOR 介质出射时可能发生全反射。此时透射为零，但能量应进入反射路径，而不是输出黑色。

Beer-Lambert 吸收造成的是随路径长度连续变化的颜色衰减。锐利、跟随切面跳变的纯黑块，优先检查屏幕样本、出口近似和全反射分支。

## 当前数据流

```text
GrabPass 背景
  -> 视空间法线偏移
  -> 基础 / 色散 / 模糊采样
  -> 折射染色与对比度
  -> 屏幕偏移可信度 + 连续代理 TIR 风险
  -> 风险曲线 x 失败回退混合强度
  -> 仅在失败区域混入环境代理
  -> 仅在失败区域应用最低亮度
  -> 基础颜色染色
```

屏幕路径仍然是风格化 UV 扰动，不把代理方向投影回屏幕。代理方向只用于获取稳定的远景环境颜色和识别近似 TIR，因此不会增加屏幕空间步进。

## 屏幕有效度

`GemScreenOffsetValidity` 根据当前屏幕坐标、纹理安全边界和请求的折射偏移计算 `[0, 1]` 可信度。偏移空间不足时：

- 继续平滑缩小屏幕偏移，避免硬 Clamp 拖出长条边缘色；
- 同时提高环境回退权重，不再完全相信被压缩后的 GrabPass 样本；
- 色散变体取 RGB 三个偏移中最低的可信度。

此有效度只表示“偏移是否仍在屏幕内”，不会用颜色亮度判断样本是否合法。真实黑色背景仍然是合法场景数据。

## 代理出口与 TIR

当前低成本出口模型参考 Filament 的球形固体近似：

1. 从相机到当前表面点建立入射方向。
2. 使用实际切面法线和 `1 / IOR` 求进入介质的方向。
3. 以对象枢轴为中心、当前表面点到枢轴的距离为半径，构造经过当前点的代理球。
4. 解析求出内部方向与代理球的下一个交点，并以球面法线近似出口法线。
5. 用出射判别式 `k` 在临界角两侧生成连续的 TIR 接近度，不再使用二值开关。
6. 临界带内同时构造直接出口与一次内部反射后的出口方向，并按 TIR 接近度连续混合。
7. 若第二次仍无法出射，保留反射方向作为环境采样方向。

这里没有 ray marching、二分搜索或可变循环。实际切面法线与代理球出口法线不必平行，因此切割宝石仍可能得到 TIR 信号；普通球体和低 IOR 材质会更平稳。

限制：模型枢轴需要大致位于宝石内部。代理球不是实际网格，凹形、强烈偏心和多部件宝石只保证视觉连续，不保证几何正确。

## 材质参数

| 参数 | 作用 | 成本关系 |
| --- | --- | --- |
| `_RefractionFallbackStrength` | 失败风险达到最高时允许混入环境代理的最大比例；普通有效透射始终为 `0` | 设为 `0` 时跳过代理出口和探针采样 |
| `_RefractionFallbackSoftness` | 同时控制屏幕边缘响应曲线和 TIR 临界带宽度 | 纯数学运算；越大过渡越宽 |
| `_RefractionFallbackRoughness` | 环境回退的探针 Mip/模糊程度 | 不增加采样次数 |
| `_RefractionFallbackTint` | 环境支撑与最低亮度的 HDR 染色 | 纯颜色运算 |
| `_RefractionFallbackFloor` | 失败区域的艺术化最低亮度；按实际回退权重渐入 | 不采样纹理；普通透射不受影响 |

内部最低亮度不是“样本失效检测”。它是用户明确控制的视觉保护，默认值很低，并在后续 `_BaseTintStrength` 阶段接受宝石基础颜色染色。

## 性能边界

- 基础、色散、模糊仍分别为 1/3/5 次 GrabPass 采样。
- 环境回退开启时增加解析式球面求交；只有实际回退权重大于 0 的像素才采样一次 `unity_SpecCube0`。
- 同一像素的透射只计算一次，背景替换与最终颜色复用同一结果。
- `_GEM_REFRACTION_DEBUG` 默认不编译；关闭时诊断输出和强制环境采样不会进入当前材质变体。
- 环境回退强度为 0 时，代理求交、环境采样和失败区域最低亮度均不影响结果。
- 没有新增 RenderTexture、额外 Pass、步进循环或常驻调试分支。

## UI 约定

“屏幕折射”组分下的“环境支撑与回退”折叠显示五个直接相关参数。说明框明确列出它读取 GrabPass、表面法线、对象位置和反射探针，不读取裂痕、絮状杂质、焦散或火彩结果。

同组末尾提供默认未编译的“折射诊断视图”。开启编译开关后，可从中文下拉中选择屏幕采样可信度、全反射接近度、回退混合权重、回退前屏幕折射、环境代理颜色或防黑最终透射。诊断时直接输出所选通道并绕过基础染色和其他组分，关闭关键词后没有运行时诊断成本。

## 后续顺序

1. 在多种凸宝石与枢轴位置上验证环境支撑默认值，调整视觉范围。
2. 将当前名字与行为固定为 `Screen + Proxy Environment` 模式。
3. 为真正的薄片或开口模型增加 `Thin / View Parallel` 模式，不伪装成固体折射。
4. 需要更可靠出口时，增加独立编译的背面深度/法线 Pass；前面 Pass 求一次真实近似出口。
5. 只有 Hero 模式才考虑多层深度、更多 TIR bounce 或场景接收焦散。
6. VR 单通道立体 GrabPass 单独验证，不和当前防黑补丁耦合。

## 参考资料

- [Unity ShaderLab GrabPass](https://docs.unity.cn/Manual/SL-GrabPass.html)
- [NVIDIA GPU Gems 2, Generic Refraction Simulation](https://developer.nvidia.com/gpugems/gpugems2/part-ii-shading-lighting-and-shadows/chapter-19-generic-refraction-simulation)
- [NVIDIA GPU Gems 3, Robust Multiple Specular Reflections and Refractions](https://developer.nvidia.com/gpugems/gpugems3/part-iii-rendering/chapter-17-robust-multiple-specular-reflections-and-refractions)
- [Davis and Wyman, Interactive Refractions with Total Internal Reflection](https://cwyman.org/papers/gi07_refrWithTIR.pdf)
- [Filament Materials Guide](https://google.github.io/filament/main/materials.html)
- [pbrt-v4, Thin Dielectric BSDF](https://pbr-book.org/4ed/Reflection_Models/Dielectric_BSDF)
- [Guy and Soler, Graphics Gems Revisited](https://doi.org/10.1145/1015706.1015708)
- [Khronos glTF Transmission Limitations](https://github.khronos.org/glTF-Tutorials/AddingMaterialExtensions/AddingMaterialExtensions_005_TransmissionLimitations.html)

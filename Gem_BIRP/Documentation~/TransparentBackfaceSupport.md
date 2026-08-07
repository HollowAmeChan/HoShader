# 透明宝石：艺术双面与稳定补光

本文记录 `Crystal Gem Transparent` 当前的艺术双面合成和两路稳定补光。双面目标是用真实背面切面提供独立的有色材质响应，不模拟物理双界面，也不维护第二套背面组分参数。

## 艺术双面

艺术双面使用一次 GrabPass 和两个几何 Pass：

```text
GrabPass：宝石绘制前的场景
  -> ForwardTransparent：完整正面折射与全部正面组分
  -> 逐对象 GrabPass：捕获正面完成后的画面
  -> BackfaceTransparent：以真实背面响应对正面执行 Soft Light
```

背面 Pass 使用 `Cull Front`，翻转实际背面法线，再复用正面的基础颜色、法线、反射、MatCap、高光、火彩、补光、内部焦散、杂质和光隙参数。它不再次混合屏幕透射，避免背景被重复采样后发灰。

背面合成只有两个调节参数和一个预览开关：

| 参数 | 作用 | 默认值 |
| --- | --- | ---: |
| `_BackfaceStrength` | 正面结果与背面结果之间的插值权重 | 0.35 |
| `_BackfaceContrast` | 背面 RGB 围绕中点拉开的幅度 | 1.5 |
| `_BackfacePreview` | 直接显示对比处理后、Soft Light 前的有色背面输入 | 关闭 |

## Soft Light 合成

背面用与正面相同的组分函数得到完整结构响应，以基础颜色代替第二次屏幕透射，再对归一化 RGB 应用对比曲线。正面颜色来自正面后的逐对象 GrabPass：

```text
backColor = saturate((saturate(backface response) - 0.5) * contrast + 0.5)
frontPeak = max(front RGB)
normalizedFront = front RGB / frontPeak
softLight = SoftLight(normalizedFront, backColor) * frontPeak
final RGB = lerp(front RGB, softLight, visibility * strength)
```

Soft Light 以背面 `0.5` 为中性点：更暗的背面响应压暗正面，更亮的背面响应提亮正面，并保留背面逐通道颜色。正面先按当前像素峰值归一化，柔光后再恢复峰值，因此结果不会超过该正面像素原有的 HDR 峰值。

`BackfaceTransparent` 输出已经完成合成的 RGB，并单独保留目标 Alpha：

```shaderlab
Blend One Zero, Zero One
```

因此背面黑位可以压暗正面，背面高光、火彩和颜色也能作为真实背面结果显现。它不是加法层、灰度乘数或逐像素最小值。

开启 `预览背面输入` 后，背面 Pass 会直接输出 `backColor`，绕过正面采样、Soft Light 和背面强度。该开关用于检查背面法线及各正面组分在真实背面上的响应，不增加 Shader 关键字或变体。

## 可见区域

正面和背面都读取 `可见性遮罩 (R)`。正面用它决定实际覆盖率；背面用它衰减与正面结果的插值权重，独立 Alpha 混合会保留已经绘制的正面 Alpha。

双面关闭时，材质关闭 `BackfaceTransparent` Pass，不保留额外 Draw。双面开启时，背面会重新计算当前已编译的材质组分，因此 UI 更简单不等于 GPU 成本消失。

## 稳定补光

两路补光是共用的艺术亮度层，不创建场景灯光。它们以 BIRP 主光与球谐天光的反方向为基准，并绕摄像机 Z 轴旋转：

```text
back direction = -(sky/main direction)
view rotation = rotate around camera Z axis
normal response -> threshold + sharpness -> fill color
```

补光颜色以加法亮层进入正面组分；在背面 Pass 中使用同一补光参数生成背面颜色，随后统一进入有色插值，不提供背面专用倍率。

## 调整顺序

1. 先完成正面的基础颜色、反射、高光、火彩与补光。
2. 开启 `预览背面输入`，确认实际背面切面、颜色和高光响应符合预期。
3. 关闭预览，将 `背面强度` 从 0 缓慢提高，观察背面进入正面画面。
4. 调整 `背面对比`，让暗切面下沉，同时保留背面高光颜色。
5. 若背面过于碎裂，应先降低对应正面高频组分强度，而不是增加背面专用倍率。

## 成本与限制

- 艺术双面增加一次几何 Pass，并重新计算当前启用的组分。
- 背面 Soft Light 不增加 Shader 关键字，但正面后新增一次逐对象 GrabPass 屏幕拷贝。
- ShaderLab 不能用材质属性条件化 GrabPass；当前单 Shader 架构下，即使双面模式关闭，这次额外拷贝仍会存在，只有背面几何 Pass 会被关闭。
- 两个透明 Pass 都不写深度，复杂凹形、自交或多层模型仍可能出现三角形排序差异。
- 该方案不提供真实厚度、出口交点或多次折射。

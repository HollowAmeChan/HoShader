# LUT 色带与精度

日期：2026-10-04。用户观察到阴影有台阶感，需区分空间分辨率、采样方式和数值量化。

## 定位

两层都由 `SAMPLE_TEXTURE2D_LOD` 配合 `sampler_LinearClamp` 采样，UV 从首个像素中心映射到最后一个像素中心；没有 floor、整数索引或 Point 采样。第一层为 255×1 RHalf，生成纹理也设为 Bilinear。因此 256 宽并不等于只能输出 256 个阴影等级。

旧第二层的问题有两个：色点之间分别使用 smoothstep，每个色点的左右切线都会归零，在 0.22、0.48、0.76 等位置制造额外平段；RGB8 写出又将细微变化量化到 1/255，部分行连续 5–8 个源像素完全同色。双线性插值不能从同色邻居恢复斜率，仅增大宽度也不能恢复丢失的颜色精度。

在独立 Unity 6000.3.15f1 / 标准 URP 17.3.0 工程中，用连续 UV 渐变调用生产的 SkinCurve/SkinResponse，浮点 GPU 读回宽 2048 的条带，排除模型法线和真实阴影的影响：原始输入最长重复 1 像素，第一层输出最长 2 像素，旧第二层却可重复 24–57 像素。

## 修正

1. 生成器改为保持单调的分段三次 Hermite（PCHIP）插值，内部切线由相邻斜率计算，不再在每个色点强制归零；保留九套配色的所有色点与冷暖端点。
2. 第二层保持 256×64，写出 RGB 每通道 16-bit PNG，导入为 RGBA64；第一层保持原生 Gradient 和 255×1 RHalf。资源路径及 GUID 不变。
3. PNG 中仍为 sRGB 编码颜色。RGBA64 在本机 Linear GPU 采样测试中不会自动解码，直接依赖 sRGB On 会错误偏亮：0.5 的源值应得到约 0.214，实际仍为 0.5。因此预制图作为编码数据导入（sRGB Off），Linear Shader 显式解码，Gamma 直接使用；普通自定义 RGB8 sRGB 纹理仍走硬件解码。

编码信息通过 .meta 的 `HoShader.SkinURP.sRGB16` 标记和隐藏材质标志 `_SkinResponseManualSRGB` 保存，复制预制 PNG/meta 后仍可识别。材质导入也会更新标志，面板没有新增技术选项。运行时直接改纹理引用须同步标志。

固定 RGBA64 是 64-bit/像素，九张纹理的基础数据合计约 1.125 MiB（不含驱动开销）。格式说明见 [Unity RGBA64](https://docs.unity.com/en-us/engine/6000.3/script-reference/unityeditor/textureimporterformat)。

## 验证

PNG 原始 RGB16 数据检查：尺寸/位深、冷暖方向、无死黑/纯白、所有通道单调、色点保留、切线连续；中间行已无重复源像素。

Gamma 与 Linear 浮点 GPU 条带：九套新色表最长重复区间均为 2 输出像素。Linear 的颜色编码探针为约 0.214，普通自定义 RGB8 探针为约 0.216；Gamma 分别为约 0.500 和 0.502，均匹配期望值。曲线输出最长 2 像素未变化。

标准 URP Forward、Forward+、Deferred 的曲线、AO、阴影、多灯、双瓣高光/探针、Rim/RimShade 回归通过；九套色表/18 个材质球渲染通过。包导入、面板绑定与固定 CBUFFER 契约通过（48 个非纹理属性、9 个纹理属性）。

Windows x64 开发构建与 Linear / D3D11 播放器通过：材质引用的 RGBA64 纹理和编码标志正确保留，四种边缘变体输出符合开关，全屏浮点颜色有限。

本地检查源为独立验证工程的 `SkinPaletteBandingValidation.Run`，2048 像素浮点 CSV 保存在 `TestResults/SkinLut/Banding`。本测试定位 LUT 模块本身的平段，不代替用户场景中的法线、阴影质量或最终显示输出检查。

# Ho 阴影接收编译开销实测

2026-11-27 在 HoShader `7bce361` 和 HoURP `bcc15df` 上测量 Skin Stylized、Cloth、Environment Lit 的 D3D11 默认前向片元。环境为 Unity 6000.3.15f1、HoURP 17.3.0、Windows x64、Ryzen 9 9950X 和 RTX 4060。

## 测量口径

在隔离工程内复制各 Shader，使用 `ShaderData.Pass.CompileVariant` 显式编译 `Fragment`、`D3D`、`StandaloneWindows64`。每包对照保留同一前向 Pass 与其余着色逻辑，使用预处理条件控制阴影接收代码是否进入片元编译。

1. 完整接收，使用默认关键字组合。
2. 移除 Ho ShadowCast 接收，保留 Ho Character、RT 阴影、原生 URP 阴影回退和其他着色逻辑。
3. 另外测试移除 Ho Character 和 RT 阴影接收的样本，保留 Ho AO 和其余逻辑。

Ho ShadowCast 的耗时降幅按 `1 - 仅移除 ShadowCast 的耗时中位数 / 完整耗时中位数` 计算。每个包使用同一工程内的对照，重复时交替测试顺序，缓存沿用工程设置。编译耗时包含编译器对整个片元程序的优化，降幅会随 Shader、关键字和编译器改变。

## 实测结果

| Shader / Pass | 色彩空间 | 每组请求数 | 完整接收 | 移除 ShadowCast | 再移除 Character / RT | 仅移除 ShadowCast 的降幅 |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| Skin Stylized / `Forward` | Gamma | 3 | 25.09 s | 4.59 s | 0.30 s | **81.7%** |
| Cloth / `Forward` | Linear | 2 | 13.37 s | 1.59 s | 0.20 s | **88.1%** |
| Environment Lit / `ForwardLit` | Linear | 2 | 7.69 s | 1.21 s | 0.16 s | **84.2%** |

单独移除 Ho ShadowCast 后，三个 Shader 的默认前向片元编译耗时均下降超过 80%。Skin、Cloth 和 Environment 的完整片元分别生成 199,592、133,284 和 125,568 字节的 DXBC。仅移除 ShadowCast 后分别降至 130,600、64,228 和 57,776 字节。

Skin 在另一个 Linear 隔离工程的单次对照为 17.02 s → 3.30 s → 0.21 s，仅移除 ShadowCast 的降幅为 80.6%。仅移除 ShadowCast 后，三个 Shader 的 sampler 数分别保持在 10、8、10 个，字节码和耗时均显著下降。

## 代码路径

三个包的默认前向片元都保留 Ho 主光接收。当材质或相机在运行时选择关闭或回退时，编译器仍需生成可达的阴影分支。Ho ShadowCast 会编译光源与 Atlas 切片选择、PCSS 遮挡搜索和过滤。Ho Character 与 RT 阴影由独立的主光解析函数处理，因此可以在保留这两项的情况下隔离测量 ShadowCast。

- [Skin 主光接收](../../Skin_URP/Runtime/Shaders/SkinHoLighting.hlsl)
- [Cloth 光照](../../Cloth_URP/Runtime/Shaders/ClothLighting.hlsl)
- [Environment 阴影接收](../../Environment_URP/Runtime/Shaders/EnvironmentHoShadow.hlsl)
- [测量版本的 ShadowCast 过滤](https://github.com/HollowAmeChan/HoShader/blob/d0898c7b284c6c66c5b6ff7dce2ba8e3aa81df6f/Skin_URP/ShaderLibrary/Shadow/Receiver/HoShadowCastSampling.hlsl)

这里的百分比只适用于实测的默认前向片元。Forward+、其他关键字、角色捕获、全量 Player 构建和 GPU 帧耗时需要各自测量。

## Ho Shadows 屏幕接收预览

Unity 6000.3.15f1 在同一隔离工程编译 `_MAIN_LIGHT_SHADOWS`、`_ADDITIONAL_LIGHTS`、`_ADDITIONAL_LIGHT_SHADOWS` 的 D3D Windows 片元。对照只切换当前材质的 `_HO_SHADOWS_SCREEN_PREVIEW`。主光及逐灯实时可见度由 RenderGraph Pass 解析。片元继续处理接收表面校验和烘焙合成。

| Shader | 旧路径请求耗时 → 屏幕预览 | DXBC 字节 | sampler | 主光与附加灯 atlas 比较指令 |
| --- | ---: | ---: | ---: | ---: |
| Skin Stylized | 24.76 s → 0.52 s | 249,496 → 31,720 | 11 → 9 | 1 + 1 → 0 |
| Environment Lit | 16.87 s → 0.42 s | 175,232 → 30,852 | 11 → 9 | 2 + 1 → 0 |

这些是各组一次明确关键字的编译请求。本轮先从请求中验证比较采样移出材质。全包编译、发布变体数和镜头 GPU 帧耗仍各用单独的基线记录。Face 与 Eye 的受管 Capture 另编了方向主光和逐灯各两份变体，四份 DXBC 都有对应表面读取，阴影比较指令为零。 [复跑入口](../../Skin_URP/Tests~/HoShadows/README.md)

Skin 的受管高负载样本同时开启 Forward+、裁切、脸部 SDF、Tension、Cookie、SSAO、反射探针 atlas 和 ShadowMask。该片元通过编译，使用 13 个 sampler，生成 54,964 字节 DXBC，没有阴影比较指令。它用于检查这组功能共用时的采样器预算。

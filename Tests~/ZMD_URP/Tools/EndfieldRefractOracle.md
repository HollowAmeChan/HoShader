# Endministrator VFXRefract：像素验证与接入合同

本页是独立测试 helper 的接入说明。它不表示正式 Shader、Feature、原 VS 或 Viewer 特效已经接入。原 DXBC、反编译文本、原材质、纹理与实验输出均在本地忽略目录，仓库只保存表达式 helper 与测试工具。

## 已完成的数值证据

- Helper：`Tests~/ZMD_URP/Shaders/EndfieldRefractExpressions.hlsl`。
- 运行工具：`Tests~/ZMD_URP/Tools/validate_endfield_refract.py`。
- 本地证据：`D:/ZMD_unpack/work/viewer_endminf_20261116/material-shader-audit-20261116/refract-oracle-v2/`。
- 未修改原 PS DXBC：189、205、288、304，3 份实际材质，68 个 case、136 个 MRT 比较全部通过。
- 颜色 MRT 最大绝对误差 `0.00019311904907226562`；MV MRT 最大绝对误差 `5.960464477539063e-8`。逐分量阈值 `3e-4 + 3e-5 * abs(native)`。
- 34 组普通 / SRP 候选的原 PS 结果，在同等 per-draw 值下，两张 MRT 均逐字节一致。原程序本身并非同一字节码：SRP 多一个实例索引，并将 `unity_LODFade.y` 从固定 `cb2[4].y` 改为 `cb2[instance * 16 + 4].y`；还存在等价临时寄存器分配差异。不能据此认定原捕获实际选择了哪个全局关键字。
- 源 SceneColor 是独立、非均匀、非线性的 64×48 HDR float SRV；输出是另建的 32×32 双 MRT。没有同一 RT 读写。主 / 辅纹理各是独立的 32×32 float SRV。
- 位移敏感性检查：dissolve 分支 `uv-particle`、`normal-mask`、`fractional-controls` 均有 1024 / 1024 RGB 像素区别于不位移的 SceneColor；`zero-strength` 和 `aux-closed` 为 0 / 1024，最大差仅 `2.384185791015625e-7`。这排除了所有测试都意外退化为无折射的情况。
- 覆盖 authored、UV / particle、normal、连续插值控制、双相机距离 fade、屏幕越界 clamp、负 HDR / >1000 clamp、零强度、dissolve 开 / 闭、非零实例索引 / LOD fade；teleport 另测原 Shader white 默认主纹理。

冻结标识：

| 项目 | SHA256 |
|---|---|
| Helper | `5ACCF6C7C3E27FF5710D64D3526448161FDBD9ABC25FBD71FDA47A536AD23A86` |
| V2 manifest | `9AC2FCEB1F47C91A83B00FB01B9553807416CE2323273D62B30322F95E62B781` |
| V2 results | `8674D017F1AE4348D5410D399BA735A307C048B17B7E05B27EF73BF4264E95D5` |
| 原 189 PS | `9A6FCA506634047472A1B4C562D62959935E1BC45D4A36C335B6F05F37120F02` |
| 原 205 PS | `A338D430E47275D8C88D06CB994240DE5F6C858AAB1B3A1DA8513C5332767229` |
| 原 288 PS | `530388FF2DBE0076CAF855340740237C2F0AAF79A07B31A2C49650BF7BC15038` |
| 原 304 PS | `3365E022074574F4F0637CF012E34D7EDBE4FCC3C571F07FD107451F16F2FBCD` |

原 PS 与 helper 共用受控的插值输入；helper 参数在当前 oracle 中编译为常量，原 PS 参数按精确 metadata cbuffer 位置上传。单 mip 纹理、受控 sampler 不等于原纹理的压缩 / mip / sRGB / 寻址验证。原 VS、原几何、skinning、原粒子模拟、blend、depth、stencil、时序、RenderGraph 快照阶段和整帧等价尚不在这组证据内。

## 变体、材质与资源

| 实际材质 | 原本地关键字 | 普通 / SRP | 阶段 | 使用位置 |
|---|---|---|---|---|
| `M_fx_endminm_gfx_62` | `_USE_DISSOLVE` | 189 / 288 | after DoF | relax 的 `root/Particle System (2)` |
| `M_fx_endminm_gfx_28` | `_USE_DISSOLVE` | 189 / 288 | after DoF | overview02 的 `all/Particle System (9)`；overview03 的 `all/glow/Particle System (10)` |
| `M_fx_common_teleport_03` | `_USE_BLEND + _USE_RBOFFSET + _USE_RGBOFFSET` | 205 / 304 | before DoF | overview02 的 `all/suikuai (1)` |

三份 `_RenderTransparentAfterDistortion` 均为 0。289 等邻号不属于本页已验证范围。

| PS 物理槽 | Dissolve 分支 | Blend / RGB 分支 | 处理要求 |
|---|---|---|---|
| t0 / s1 | `_RefractTex` | `_RefractTex` | 保留实际原纹理 descriptor / sampler；teleport 的 PPtr 为空，原 Shader 默认 **white** |
| t1 / s2 | `_DissolveTex` | `_BlendTex` | 不把两个语义槽混同为任意 `_SampleTex0` |
| t2 / s0 | `_SceneColorTexture` | `_SceneColorTexture` | 原 `s_linear_clamp_sampler`；专用 HDR、只读快照 |

两条 PS 均不读取 SceneDepth、灯光、历史颜色。普通 ZTest / stencil 仍由 attachment 固定功能执行，不能因为 PS 不采 depth 而省略。Main / Aux / Scene 的所有采样都是带原 `_GlobalMipBias` 的 `SampleBias`；不得无依据改为 SampleLevel(0)。

## 精确参数映射

下面 byte offset 均在原 `UnityPerMaterial`（PS b3）内；普通与 SRP 相同。接生产时建议保留左列原 uniform 名称，右列只是本测试 helper 的 struct 成员。生产 cbuffer 可以重新打包，但工厂要按 **uniform 名**复制，不能拿原二进制 buffer 布局生硬套入新的 cbuffer。

共同 material 字段：

| 原 uniform | byte offset | 消费分量 | Helper / 用途 |
|---|---:|---|---|
| `_UseNearCameraFade` | 0 | x | `useNearFade` |
| `_NearCameraFadeDistanceStart` | 4 | x | `fadeStart` |
| `_NearCameraFadeDistanceEnd` | 8 | x | `fadeEnd` |
| `_NearCameraFadeDistanceStart2` | 12 | x | `fadeStart2` |
| `_NearCameraFadeDistanceEnd2` | 16 | x | `fadeEnd2`，允许反向区间，不能排序端点 |
| `_SurfaceType` | 32 | x | `surfaceType`；仅第二 MRT 的 MV gate |
| `_EnableTransparentMV` | 36 | x | `enableTransparentMV`；仅第二 MRT 的 MV gate |
| `_RefractIsNormal` | 40 | x | `isNormal`，原是连续 lerp，不强转 bool |
| `_Intensity` | 44 | x | `intensity` |
| `_TintColorAlpha` | 48 | x | `tintAlpha` |
| `_Bi_Refract` | 52 | x | `biRefract` |
| `_RefractTexUVRotate` | 64 | x | `mainRotation`，单位 degree |
| `_DisableParticleInstanceColor` | 72 | x | VS 色值处理；不在 helper 参数中 |
| `_RefractDir` | 80 | xy | `direction` |
| `_RefractTex_ST` | 96 | xyzw | `mainST` |
| `_RefractUVSpeed` | 112 | xyzw | `mainSpeed`；xy × 原 clock，zw × particle.x |

Dissolve 分支独有：

| 原 uniform | byte offset | 消费分量 | Helper |
|---|---:|---|---|
| `_DissolveUVRotate` | 128 | x | `auxRotation` |
| `_DissolveScheduleOffset` | 132 | x | `dissolveOffset` |
| `_DissolveEdgeSharp` | 136 | x | `dissolveSharpness` |
| `_DissolveAffectBlend` | 140 | x | `dissolveAffectBlend` |
| `_DissolveTex_ST` | 144 | xyzw | `auxST` |
| `_DissolveUVSpeed` | 160 | **xy** | `auxSpeed`；源 PS 不消费其 zw |

Blend / RGB 分支独有：

| 原 uniform | byte offset | 消费分量 | Helper |
|---|---:|---|---|
| `_UseMainTexAsMask` | 60 | x | `useMainAsMask` |
| `_BlendTexUVRotate` | 128 | x | `auxRotation` |
| `_UseBlendTexAsAlpha` | 132 | x | `useBlendAsAlpha`；1 时 **R 通道作 alpha**、RGB 贡献改为 1 |
| `_BlendTexUseRefract` | 140 | x | `blendUseRefract` |
| `_BlendTex_ST` | 160 | xyzw | `auxST` |
| `_BlendTexUVSpeed` | 176 | xyzw | `auxSpeed`；xy × clock，zw × particle.y |
| `_BlendColor` | 192 | xyzw | `blendColor`；RGB 颜色上传需按原 Color 语义线性化，alpha 不转换 |
| `_GOffset` | 212 | x | `gOffset` |
| `_RBIntensity` | 216 | x | `rbIntensity` |
| `_RBOffset` | 224 | **xy** | `rbOffset`，原系数 0.01 |
| `_RBMainColorMask` | 240 | **rgb** | `rbMainMask`，原 metadata 为 Color，导入时与 `_BlendColor` 一样线性化 |
| `_RBOffset1ColorMask` | 272 | **rgb** | `rbOffset1Mask` |
| `_RBOffset2ColorMask` | 288 | **rgb** | `rbOffset2Mask` |

三个 RB mask 的原 `m_Type` 均为 0（Color），不能因为属性名称含 Mask 就当作 Vector。当前 authored 取值为 0 / 1，转换前后相同；本 oracle 的非整数合成控制是在 `source_values` 线性化之后以明确的 upload-space 值覆盖。生产 Shader 可用 Vector 存已经线性化的上传值，但 importer 仍须按原 metadata 类型转换，避免遗漏或二次转换。

全局 / per-draw 字段：

| 原来源 | 精确位置 / 消费 | 建议生产接口 |
|---|---|---|
| `_GlobalMipBias` | PS b1 c26.x | `_EffectGlobalMipBias` → `mipBias` |
| `_VFXParams0.w` | PS b1 c105.w | `_EffectTime` → `time`，必须来自明确的源 clock adapter |
| `_ScreenSize.zw` | PS b1 c0.zw | 当前 raster viewport 的 1 / width、1 / height，不能拿 SceneColor 分辨率倒数代替 |
| `_ViewMatrix` | PS b0 c0..3 | 当前相机 GPU 空间对应的 world-to-view |
| `_InvViewProjMatrix` | PS b0 c24..27 | 与当前 raster projection / jitter 一致的 inverse GPU VP |
| `unity_LODFade.y` | 普通 PS b2 c4.y；SRP PS b2 `[instance*16+4].y` | `_EffectLodFade.y` → pixel input `lodFadeY` |
| `unity_Float4x5_Param2` | 原 VS per-draw row13 | `_EffectInstanceColorSubtract`，先在 VS 处理 COLOR |
| `_DisableAnimateVert` | 原 VS b0 c1.x | `_EffectDisableAnimateVert`，只关相机方向位移 |

注意：这两个 Refract 原 PS **直接用全局 `_VFXParams0.w`**，原 VS 也没有 VFXBase 的 instance row14 时间控制。不得直接复用 `EndfieldEffectVertex` 已经套用 `_EffectTimeControls` 的时间或 UV。可以继续由 Viewer 用受控动画时钟提供 `_EffectTime`，但它与原全局 clock 的适配要独立记录。

## ISGN packing 与原 VS 差异

真实 PS 输入签名来自原 DXBC 的 ISGN chunk；反编译文本把语义编号整体偏移，而且 304 将两个不同语义错显示为同名 `TEXCOORD1`，不可照抄。

| 输入 | 189 / 288 register.mask | 205 / 304 register.mask | 语义值 |
|---|---|---|---|
| `SV_Position0` | r0.xyzw（用 xyz） | r0.xyzw（用 xyz） | raster pixel coordinates 与 device z |
| `TEXCOORD0` | r1.xyzw（PS 用 xy） | r1.xy | 原 UV0，不在 VS 做 scroll / rotation / ST |
| `TEXCOORD1` | r2.xyzw（PS 用 xz） | **r1.zw** | 原 UV1 / particle custom；x main phase；y blend phase；z dissolve schedule |
| `TEXCOORD2` | r3.xyzw（PS 用 w） | r2.xyzw（PS 用 w） | 已经处理 instance color 的 COLOR；PS 只消费 alpha |
| `TEXCOORD3` | r4.xyz | r3.xyz | 当前 **非 jitter clip x,y,w** |
| `TEXCOORD4` | r5.xyz | r4.xyz | 上帧 **非 jitter clip x,y,w** |
| `TEXCOORD5` | SRP 独有 r6.x uint | SRP 独有 r5.x uint | `SV_InstanceID - baseInstance`，nointerpolation |

最小生产 Refract VS 应当独立实现以下步骤，而不是调用 VFXBase VS 后再补救 UV：

1. 保留 source UV0、UV1 原值传给 PS；全部 scroll / rotate / ST 在 PS 执行。
2. `COLOR *= _DisableParticleInstanceColor != 0 ? 1 : 1 - instanceColorSubtract`，这里对 alpha 也生效。
3. 刚体 particle / mesh 路径：object-to-world 后，沿 to-camera 方向位移 **0.001 world unit × (1 - DisableAnimateVert)**。原 Refract 没有 VFXBase 的距离相关 `_VertCameraOffset`。
4. 原 VS 的 normalize(to-camera) 从初始 POSITION 的 object transform 计算；source skinning 路径在另一段解码，不能把控制刚体的验证扩展为原 skinning 已等价。原 bytecode 按 per-draw flags、skin矩阵 buffer 处理 current / previous position，helper 未移植或验证这段。
5. 当前非 jitter clip 来自原 `_NonJitteredViewNoTransProjMatrix` 作用于 camera-relative world；输出 x,y,w 给 PS 的 MV 支路。实际 raster `clip.x -= clip.w * jitter.z * 2`，`clip.y += clip.w * jitter.w * 2`。生产若使用 URP 自带 jittered VP，不能再加一次源 jitter。
6. 上帧 clip 涉及 previous camera、previous object transform、per-draw motion flags、部分 skinning / previous-position 输入。当前实现只有独立 PS 表达式，因此生产 MVP 阶段可隔离 MV 输出，而不能用 current=previous 冒充完整 MV 恢复。

`EndfieldEffectAttributes` 的 `uv:TEXCOORD0`、`particle:TEXCOORD1`、`color:COLOR` 可作为材质族共享的顶点输入类型。它的预变换 varyings 和 `EndfieldEffectVertex` 不能直接复用；Refract 应有独立 varying / vertex / fragment。原 304 的 xy/zw 同寄存器只是链接 packing，在新的生产 VS/PS 都由同一 Shader 编译时可以重新 pack，但 UV0 和 UV1 语义不能互换。

## Screen UV、D3D 方向与快照合同

原 PS 使用：`sourceScreenUV = rasterSVPosition.xy * _ScreenSize.zw`。D3D11 的 y 原点在顶部，offset 的 y 也按这个纹理方向使用。不能先 `GetNormalizedScreenSpaceUV` 或 `_ScaleBiasRt` 翻一次，再在 scene sample 包装函数翻第二次。

相机距离的重建使用 **同一个原 raster UV**，然后才构造 `ndc = uv * (2,-2) + (-1,1)`，device z 原样进入 GPU inverse VP；再经 view matrix 取 `abs(viewZ)`。可复用生产 `EndfieldEffectSourceWorldPosition` 的 URP adapter 后做 `abs(TransformWorldToView(ws).z)`；此 adapter 等价性仍需生产 wrapper 的独立测试，而不能把本 helper 的受控源矩阵验证自动算给它。

对于当前已限定的 full-viewport、D3D11、non-XR、MSAA=1、non-dynamic-resolution Game camera，最小可审查方案是：

1. 独立 Shader `HoShader/Endfield/Refract`；两个互斥 custom LightMode：before DoF、after DoF。不要增加会被 URP 常规透明重复绘制的 UniversalForward / SRPDefaultUnlit pass。
2. 每个阶段复制 **当时的 active HDR color** 到相同 size / format 的私有 snapshot。当地 `HoUrp17.3.0/Samples~/URPRenderGraphSamples/BlitWithFrameData/BlitRendererFeature.cs` 已有 `renderGraph.AddCopyPass(activeColor, snapshot, ...)` 示例。优先相同 descriptor 的 copy，以保留方向、HDR 和像素对应；禁用 mip 自动生成，MSAA 保持 1。
3. Refract raster pass 显式 `UseTexture(snapshot, AccessFlags.Read)`；输出仍是 active color，绑定 active depth 作 source ZTest。快照与输出 handle 必须不相同。按本工程已有 overlay 方案声明 global state 后绑定专用 `_EndfieldRefractSceneColor`，再 DrawRendererList。
4. Scene 采样函数在线性 clamp 下读取 snapshot，使用原 global mip bias；若未来出现 RTHandle storage scale / viewport rect / dynamic resolution，显式区分 **source screen UV** 和 **snapshot storage UV**，仅在采样入口转换 storage。未经测试的情形继续拒绝，不无声缩放。
5. 三份当前材质 `ZWrite=0`。`gfx62` source ZTest=4，`gfx28` / teleport source ZTest=8；Cull=0，StencilComp=8，Ref=0，ReadMask=255。原 RT0 blend 为 `[_SrcBlend] [_DstBlend], Zero One`；实际 RGB 是 5 / 10。材质保存的 `_AlphaSrcBlend/_AlphaDstBlend` **没有被原 Refraction pass 消费**，不能照搬那些 floats。
6. stage gate 与当前 `EndfieldEffectStage` 的 before / afterDoF 开关保持一致，并分别记录 draw 与 snapshot 执行诊断；错误阶段无差异、关闭无差异和单次绘制都要再测。

**顺序仍待证明**：原 pass LightMode 是 `Distortion`，VFXBase 是另一条 pass。仅由材质关键字和 ShaderLab 标签无法证明源 SceneColor 包含哪些 VFXBase、其他透明、先前折射。可先用明确标注的 Viewer adapter 顺序 `VFXBase → copy stage HDR → Refract` 来接通能力，但必须把“VFXBase / Refraction 原始互序与快照内容待源捕获证实”保留为单独边界。不能把这个顺序称为已还原，也不能把每个折射 draw 后再复制当作默认源行为。

## MV 输出隔离

helper 保留并验证了原第二 MRT 的编码：当前 / previous clip.xy 各除以 `max(w,1e-8)`，delta.y 反号，`sign * fourthRoot(abs(delta * .5)) * .5 + .5`，再乘 `saturate(1 + EnableTransparentMV - SurfaceType)`、仅 clamp 上限 1，最后 z=1、w=0。

这不是 URP 的标准 motion-vector RG 编码。原 pass 的 RT1 还有 `[_MVSrcColorBlend] [_MVDstColorBlend], One One`（三份实际值 3 / 6），意味着响应式 / TAA 消费者合同也尚未迁移。建议初期生产 Shader 仅写 color；保留独立未来 MV pass / feature 接口及原 `_EnableTransparentMV/_SurfaceType` 证据，不把原 RT1 直接接到 URP motion texture。三份 authored 当前 enable=0、surface=1，原两通道 gate 为零，但这不等于所有特效的 MV 都可忽略。

## 重跑

先准备新空目录，CPU 编译 68 组 HLSL 并检查原签名；此步不创建 GPU：

```powershell
python D:/Unity_Fork/HoShader/Tests~/ZMD_URP/Tools/validate_endfield_refract.py --output D:/ZMD_unpack/work/refract-new-run
```

获得独占 GPU 窗口后，执行冻结 manifest；原字节码、纹理、cbuffer、输入 JSON 和 helper 的 hash 漂移会拒绝：

```powershell
python D:/Unity_Fork/HoShader/Tests~/ZMD_URP/Tools/validate_endfield_refract.py --execute --output D:/ZMD_unpack/work/refract-new-run
python D:/Unity_Fork/HoShader/Tests~/ZMD_URP/Tools/validate_endfield_refract.py --summarize --output D:/ZMD_unpack/work/refract-new-run
```

接生产后必须增加“原 DXBC vs 实际 production Core + wrapper”一组相同 fixture，不能只继续引用本独立 helper 的成功；随后还需原场景多时刻、overview03 2.9–3.25 秒叶子窗口、保存重开、自然 Player 帧和受控 A/B。LitEffect 的 GBuffer / VAT 障碍不因 Refract 表达式验证通过而消失。

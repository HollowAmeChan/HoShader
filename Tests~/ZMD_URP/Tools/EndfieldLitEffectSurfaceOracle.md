# LitEffect surface 与五 MRT 对照

这是隔离测试 helper，不是生产 Shader 或最终光照。原始 DXBC、材质、反编译文本、buffer 和输出保留在本机 `D:/ZMD_unpack/work/`；仓库只保存独立表达式与测试工具。

## 当前状态

- `Shaders/EndfieldLitEffectSurface.hlsl` 把 surface、parallax、emissive 和 HGBuffer packing 分开，保留独立的原 deferred-light consumer 与 VAT 顶点输入接口。
- `Tools/validate_endfield_liteffect.py` 默认只执行 CPU 编译、签名与字节合同检查。不会启动 Unity 或创建 GPU device。
- 首轮本机 `material-shader-audit-20261116/liteffect-surface-oracle-v1` 已准备 **144 cases**：6 份非 VAT 材质 × 12 个控制组 × 普通 / SRP 两份候选。原程序与 helper 的五 MRT、控制 VS 的语义 register/mask、精确 typed cbuffer 上传已通过准备检查。
- 已取得串行 GPU 窗口运行未修改的原 PS：**144 / 144 cases、720 / 720 MRT 对照通过**。独立脚本又直接读取全部 raw 像素、各 replay report、原 PS hash 与输出 SHA 复核；5 张 MRT 的最大绝对误差依次为 `0.00048828125 / 0 / 2.9802322387695312e-8 / 1.1920928955078125e-7 / 8.940696716308594e-8`，均满足逐分量阈值。
- 72 组普通 / SRP 原程序在同等 per-draw 值下，全部五 MRT 逐字节相同。此实验没有证明源捕获实际选中哪组全局关键字。
- 12 个 material / candidate 的 surface-controls 与关闭视差组，每组均有 `1024 / 1024` 像素 RGB 发生变化。首轮 emissive Fresnel 只在 `2 / 1024` 像素产生超过 `1e-6` 的增量，敏感性偏弱；已另 CPU 准备 6 组负 bias 增强补测，待独占 GPU 窗口，尚不计入通过结论。

冻结标识：

| 项目 | SHA256 |
|---|---|
| Helper | `AAA7B6378032144638537E6A4BDA033BC9E78AB280833352155D39F49F292FD6` |
| V1 manifest | `1AED5E2D2283130D8B2EA7289C02E703DBFE4F37E1ED6DFB4C37241598E3F64D` |
| V1 results | `224E64E77CD0C40AC2D331DF08CDEC68D726A86AAC728191B1191331E11B2783` |
| 独立 raw 复核 | `D4EA75BE6DB16A282C69F82751DC6DEA5C6044752CAF3181035DEB310D8E0284` |

权威源是 `D:/ZMD_unpack/work/viewer_endminf_20261116/material-shader-audit-20261116/exact-material-shader-audit.json`。Shader identity 为 `CAB-2c811ef28608ab220ecdb5c4e0629d2d:6428594484694422749`；实际运行时全局关键字和捕获所选候选仍待证明。

| 材质组 | 普通 / SRP 候选 | 本轮范围 |
|---|---|---|
| `M_fx_endminm_gfx_01 / 38 / 27` | 229 / 334 | `_PARALLAX_MAP` pixel surface |
| `M_fx_endminf_1232 / 2414 / 2416` | 232 / 337 | `_EMISSIVE_MAP + _PARALLAX_MAP` pixel surface |
| `M_fx_endminf_idle_rock_01` | 288 / 393 | 默认排除；原 VAT vertex adapter 单独保留 |

`--include-vat-pixel` 只会把最后一份原 PS 纳入受控插值输入的对照，绝不会执行或证明原 VAT 顶点动画。

## 输出与接口

| 目标 | 原输出含义 | 本 helper 字段 |
|---|---|---|
| MRT0 | parallax + emissive radiance，alpha 固定 0.5 | `emission` |
| MRT1 | 原非线性 MV 编码、AntiFlicker / TAA mask | `motionTaa` |
| MRT2 | metallic、occlusion、0、profile 高位 / 3 | `metallicAoProfile` |
| MRT3 | Y 轴 oct normal、roughness、profile 低位 / 3 | `normalRoughnessProfile` |
| MRT4 | base color，alpha 固定 0 | `baseColor` |

原 PS 不采 SceneColor、SceneDepth 或灯光。MRT0 不包含完整的基础色受光；接入 URP 时，原 deferred lighting 必须作为独立的审核接口处理。不得将 MRT0 直接视为最终颜色，也不得用 Character 光照替代后声称已恢复源行为。

`EndfieldLitEffectEvaluate` 输出 `EndfieldLitEffectSurface`，包括原法线、金属度、粗糙度、AO、基础色及分开的 parallax/emissive radiance。`EndfieldLitEffectPackGBuffer` 单独产生五张原编码附件。七个 `ENDFIELD_LIT_SAMPLE_*` 宏明确区分物理纹理语义；NOISE 用 `SampleGrad`，其余用原 bias 的 `SampleBias`。

保留的源细节：

- normal 使用 `R * A` 与 G 解码；重建 Z 来自**未乘 NormalScale 的 XY**，背面处理只翻转 Z 分量。
- 视差 mask 支持 Base alpha / MRO alpha、独立 mask、连续混合控制和原 `> 0.01` 门限；不把连续值转 bool。
- 视差步数是原 metadata **type 5 / uint32**。334 / 337 的 byte offset 是 384；393 是 528。写浮点数 5 的位型会被原 `asuint` 误读，不能复用全浮点 buffer uploader。
- march count 上限 20；原 ray denominator、march 初值、交点插值、ParallaxMap 的 **G** 通道、`floor(FresnelStrength)`、pulse、距离亮度、clamp 与曝光顺序保留。`MinBrightness=1` 的源除零没有静默修正。
- NOISE 梯度始终来自 UV0 的 `ddx_coarse / ddy_coarse` × `_GlobalMipBiasPow2`，不是当前选择 UV 的导数，也不额外乘 tiling。
- Emissive 的 per-draw row 11 / 13 / 15 分别承接 disable、color override、albedo override；原 channel color、Fresnel 和曝光顺序独立保留。
- SRP `UnityPerDrawArray` 按原 256-byte stride 与真实实例索引上传；motion-profile 使用实例 3。不能只修改 LOD 字段或复用实例 0。

## 输入与证据边界

每个 case 保留 `upload-values.json`、五份 PS cbuffer raw、`cbuffer-upload-contract.json`、原/helper JSON、CPU 编译字节码。合同逐字段记录原 byte offset、metadata type、wire type、float32/uint32 读回值和原始 hex。manifest 冻结原 Shader、helper、脚本、runner、输入资源 hash；执行时遇到漂移直接拒绝。

当前材质参数来源于 exact 原材质与 Shader 默认值，并按原 metadata Color 语义线性化。合成控制组在此之后写入明确的 upload-space 值。全局 clock / exposure / camera / per-draw 值与插值输入均为声明过的受控实验，**不是原游戏帧恢复值**。

纹理是独立的 32×32 单 mip float SRV；authored 组的缺省 parallax noise / mask 保持原 black 的被消费 R 通道，其余非空原纹理槽使用非均匀合成图案。它们检验 Shader 表达式，不检验原贴图压缩、mip、sRGB 或采样寻址完整性。渲染输出另建为五张 32×32 float MRT，无 RT 同时读写。

12 个控制组涵盖 authored、surface 连续参数、3 步与超过上限的整数 march、独立 mask、mask channel、关闭视差、正交与背面、emissive channel / instance、emissive Fresnel、非零 SRP 实例与 profile / motion、HDR 与负颜色。预期误差门限先沿用逐分量 `3e-4 + 3e-5 * abs(native)`，只有实际对照数据才能说明是否合适。

## 运行

准备新空目录；本命令不创建 GPU：

```powershell
python D:/Unity_Fork/HoShader/Tests~/ZMD_URP/Tools/validate_endfield_liteffect.py --output D:/ZMD_unpack/work/liteffect-new-run
```

取得独占 GPU 窗口后才执行冻结 manifest：

```powershell
python D:/Unity_Fork/HoShader/Tests~/ZMD_URP/Tools/validate_endfield_liteffect.py --execute --output D:/ZMD_unpack/work/liteffect-new-run
```

执行将逐项运行未修改的原 PS DXBC 与 helper，并比较全部五 MRT。有限值、单个控制组或只有 MRT0 通过都不足以验收。原 VS / VAT、真实几何、skinning、粒子历史、固定功能、deferred lighting、生产场景与整帧等价仍单独审核。

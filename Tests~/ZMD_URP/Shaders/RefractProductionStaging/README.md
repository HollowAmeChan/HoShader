# Refract 生产实现暂存

这三个文件按最终 `ZMD_URP/Runtime/Shaders/` 相邻 include 布局编写，当前仅暂存，不被唯一 Unity 工程或 UPM Runtime 自动使用。主线程 review、落地并接入 Feature 后，仍须实际 Unity Shader 编译、快照与逐阶段渲染、保存重开及 Player 验证。

## 范围与合同

- Shader：`HoShader/Endfield/URP/Refract`，独立于原 VFXBaseV2 材质族。原 family 是 `HGRP/Effect/VFXRefract`。
- 精确程序：189 / 288 的 `_USE_DISSOLVE` → `_ENDFIELD_REFRACT_DISSOLVE`；205 / 304 的 `_USE_BLEND + _USE_RBOFFSET + _USE_RGBOFFSET` → `_ENDFIELD_REFRACT_BLEND_RGB`。两条独立 `shader_feature_local` 保留四种关键词组合；`_EffectNativeProgram` 必须与选中分支匹配，无关键词、两个关键词或未知程序均由 Core discard。
- `_EffectContractValid` 和 `_EffectNativeProgram` 缺省为 0；新建材质不会未经源合同验证便绘制。Importer 仍需核对源关键词、实际读取的参数、原纹理与固定功能状态。
- 两个 custom LightMode：`EndfieldRefractBeforeDOF`、`EndfieldRefractAfterDOF`。没有 URP 常规透明 forward fallback，不会因常规透明列表重复绘制。
- RGB blend 来自 `_SrcBlend/_DstBlend`；alpha 固定 `Zero One`，保留目标 alpha。原材质保存的 alpha blend floats 不会伪装成这个 pass 的消费者。保留源 Cull、ZTest、ZWrite、Stencil reference/read-mask/compare，Stencil 三条操作均 Keep。
- Main / Aux 保留各自纹理 sampler；场景快照使用 `sampler_LinearClamp`。三类采样均使用 `_EffectGlobalMipBias`，不强制 LOD0。teleport 的原空 Main PPtr 保留 Shader 的 white 默认，不造原 Texture。

## 只读快照 Feature 接口

| 全局接口 | 合同 |
|---|---|
| `_EndfieldRefractSceneColor` | 该阶段 active HDR color 的独立、不可变 snapshot；不能与当前输出 attachment 相同 |
| `_EndfieldRefractSceneColorValid` | Feature 在该次 draw 前设 1，结束后清零；缺省或非法值使 Shader discard |
| `_EndfieldRefractSnapshotStage` | before DoF 为 0，after DoF 为 1，与材质 `_RenderTransparentAfterDOF` 及 Pass 必须一致 |

Feature 必须先验证 full viewport、D3D11、non-XR、MSAA=1、非动态分辨率，声明 snapshot read dependency，绑定当前 active depth 以保留源固定功能深度测试。Copy 与输出使用相同尺寸／格式／方向，不开 mip 自动生成。当前 Shader 直接用 raster `SV_POSITION.xy / current viewport size`，不额外作 `_ScaleBiasRt` 翻转或未验证的 RTHandle storage 缩放。

前后两个阶段各有自己当时的 snapshot；同一阶段各折射 draw 读取同一张快照，不默认为每个 draw 重拍。`VFXBase → stage copy → Refract` 可作为明确 Viewer 顺序适配，但原 VFXBase／Distortion 互序和原 SceneColor 内容仍待捕获证实。`_RenderTransparentAfterDistortion != 0` 当前直接拒绝。

## 独立顶点与时间接口

- UV0.xy 与 UV1.xyz 不经过 VFXBase 的 scroll、ST 或 `_InParticle` 预变换；main particle phase 用 UV1.x，blend phase 用 UV1.y，dissolve schedule 用 UV1.z。变换均在原 PS 表达式中完成。
- 刚体粒子／Mesh 路径：先计算原 object-to-world POSITION 的 to-camera 方向，再偏移 `0.0010000000474974513 * (1 - _EffectDisableAnimateVert)` 世界单位。没有 VFXBase 距离型 `_VertCameraOffset`。零长度 to-camera 的原 normalize 未加任意 epsilon；原 skinning／previous-position 解码没有被宣称已移植。
- `_EffectInstanceAlphaSubtract` 明确映射原 VS instance row13.w；`_DisableParticleInstanceColor != 0` 时跳过减值。源 PS 只读取结果 alpha，所以不继承未消费的 RGB 减值参数。288 原 VS L375–378 是独立源证据。
- `_EffectTime` 直接作为原 `_VFXParams0.w` 的显式 Viewer 局部秒数适配；不套 VFXBase `_EffectTimeControls`。原全局 phase 尚未恢复。
- `_EffectLodFade.y` 保留原 PS 的 LOD 不透明度控制，`_EffectGlobalMipBias` 保留原全局采样 bias。
- `_BlendColor` 与三个 `_RB*ColorMask` 的原 property metadata 都是 Color（m_Type 0）。Importer 需要按源 Color 规则转 linear **一次**；生产属性用 Vector 接收已经上传空间的数值，Core 不再次 gamma 转换。UV speed、direction、offset 等源 Vector 不作颜色转换。

## MV 边界

原第二 MRT 的编码与 blend 不是 URP motion-vector 合同。Expressions 保留原纯 MV 函数及 `_SurfaceType/_EnableTransparentMV` 的明确延后接口，便于独立后续验证；生产 Fragment 仅返回 `SV_Target` color，没有写 URP MotionVectors，没有补造 previous transform，也没有使用 current=previous 冒充恢复。

## 数值重验

Oracle 新增 `--production-expressions`，读取**实际将落地的 Expressions include**，同时调用同一个 `EndfieldRefractBuildParameters()`；它不再手写另一份生产参数映射。选中的 sibling Core 也会冻结 SHA，确认它确实 include 并调用该映射。以下准备步骤只使用 CPU D3DCompile，不创建设备：

```powershell
python D:/Unity_Fork/HoShader/Tests~/ZMD_URP/Tools/validate_endfield_refract.py `
  --production-expressions D:/Unity_Fork/HoShader/Tests~/ZMD_URP/Shaders/RefractProductionStaging/EndfieldRefractExpressions.hlsl `
  --output D:/ZMD_unpack/work/refract-production-new-evidence
```

获得独占 GPU 窗口后才能运行 `--execute --output 同一目录`。旧 helper 的 68-case 双 MRT 原 DXBC oracle 通过，不自动等于这份生产 include 已经 GPU 通过；本轮只准备并 CPU 编译了新的 68-case manifest。

Pixel fixture 仍采用受控插值、单 mip float 纹理、原矩阵与独立 nonlinear HDR SRV。它验证原 PS 对实际生产表达式与 uniform 映射的数值，不覆盖生产 URP 顶点／raster／view-distance adapter、原几何／skinning、真实压缩纹理采样、固定功能 blend/depth/stencil、Feature 快照时序或整帧一致。

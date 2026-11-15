# 原地板的相机传输边界

2026-11-15。此页补充 [NativeMenuFloorConsumer](NativeMenuFloorConsumer.md) 的完整原 VS/PS、原 4v6i 与原 BC7 检查，分别保留早期重复 Y 反射的失败，以及后来正确相机 basis 的实际通过结果。

## 当前结论：原矩阵已包含 Y 翻转

原 Floor VS 的 VP xyz 四行与捕获相机 observed VP 逐 bit 相同，沿 captured Up 的尺度约为 `-5.1041544215`；原相机数据也明确记录 `gpuYFlip=-1`。这个固定捕获程序已经输出 native GPU clip 坐标，不能再乘一次 `_ProjectionParams.x`。普通角色的 URP 顶点路径本身已经使用离屏 GPU 投影；额外反射地板会使两者处于相反的纵向坐标系。

新的 `EndfieldNativeFloorCameraBasisChecks` 在运行前冻结 **IdentityRows** 合同：原 VS/PS、raw CB、BC7 与全部 mip 均不改，camera/direct 使用相同物理行；不翻 clip Y、PS 像素中心、导数或 raw 行，不按结果搜索变换。camera route 仅另行观测投影符号 −1。旧反射明确作为必须拒绝的负控保留。

Unity 6000.3.15f1 / D3D11 / Linear / RTX4060 实际完成 15 次 direct draw、17 次相机请求，32 张 RGBA32Float raw。独立审计重读全部 524,288,000 分量，结果如下：

| 正确 basis 检查 | 结果 |
|---|---|
| camera/direct 的15组同物理行完整比较 | 逐 bit 相同 |
| 九个正式 MRT 对原 native / 旧 direct | 147,456,000 分量在原固定 `2e-5 + 2e-5×abs(expected)` 内全部通过 |
| 六组诊断的完整几何 mask | 全部等于原 native 的643,261像素覆盖，物理行0–275 |
| CPU 像素中心与投影符号 | 1,929,783个受检像素通过 |
| 额外 Y 反射负控 | 被 IdentityRows 合同拒绝 |
| 原源文件、mesh bounds、scene恢复 | 全部通过 |

因此下文20,770个超限分量属于**已经隔离的错误反射合同**，不再是正确固定相机路径的未解决采样差异。此结果仍只验证该捕获 basis；不是自由机位材质、原 live raster/depth/stencil/blend 或游戏整帧验收。

| 正确 basis 证据（相对 `Tests~/ZMD_URP/`） | SHA256 |
|---|---|
| `Research/NativeFloorCameraTransport_20261115/composite-spatial-contract-independent-v1.json` | `D8A206AE8A3B823933AA2F8DA828C314A43373C9D133AC5F32AD6468CB322E54` |
| `Research/NativeFloorCameraTransport_20261115/camera-basis-input-v1.json` | `85D9E135306B1ED5AEC0EFC3E7FD9D8D5D25ABCD9C7B490E36318A97A16D9CCB` |
| `UnityProject/TestResults/NativeFloorCameraBasis-20261115-092300-598-v1/native-floor-camera-basis.json` | `16D0B1EBA7D3737629FBFEAC6C9C288141D4DCE571A017A315979827397B41D0` |
| `Research/NativeFloorCameraTransport_20261115/camera-basis-independent-review-v1.json` | `717BDB53EF0E38829D6DF1F296A62768352773C7BC9E96F9FB444CACBD8FA9EA` |

## 墙面的同一 basis 修正

原墙 VS 的完整1312-byte View CB与地板相同，Global CB前320字节也相同；特殊顶点变形开关均为0。独立原矩阵审计同样证明墙已经处于该native clip basis。因此另建测试shader，只删除旧scene wrapper中唯一额外的clipY反射行，原入口、binder shader.name、网格、CB、BC7、受控noise及完整程序均保留。通过显式Shader对象引用区分新旧路径，不全局替换旧场景着色器。

V1实际图像检查已经通过，但独立控制shader的紧凑单行文本引起4条#line编译警告，总报告明确FAIL。V2仅将该控制文本展开成规范逐行格式，去空白后逐字符相同；不筛选消息，也不放宽零编译消息门槛。V1源、manifest、五张raw和失败报告继续保留。

V2实际Unity运行通过：camera/direct、direct/旧Unity direct、camera/旧Unity direct三条完整RT0比较均**逐bit一致、最大误差0**。独立全屏SV_Position和投影符号控制通过，源文件集合、bounds与scene恢复通过，编译消息为空。旧反射作为IdentityRows负控拒绝；即使按历史规定反转完整raw行，仍复现原5,060个超限分量。

这里的墙面reference是**旧的受控Unity direct**，没有未修改原DXBC的独立native墙面raster oracle，不能把本节写成墙面对原生程序已逐像素相等。它关闭的是已声明固定输入的Unity直接/相机两条路径差异，仍不验收原live blend/depth/stencil或游戏整帧。

| 墙面证据（相对 `Tests~/ZMD_URP/`） | SHA256 |
|---|---|
| `Research/NativeFloorCameraTransport_20261115/wall-spatial-contract-independent-v1.json` | `27030752767A256FF74EC5C92D575198E3DA8FF53C4F8A94BE900DF2C45B7A72` |
| `Research/NativeFloorCameraTransport_20261115/wall-camera-basis-input-v2.json` | `B36467708BFDAABB62FB4FB08EA6311397C3A574DDE23414A39694AF4C3889F1` |
| `UnityProject/TestResults/NativeWallCameraBasisV2-20261115-093843-157/native-wall-camera-basis.json` | `155D275B50AEBD460D62C923A687A34947FEB2128D14FF6FB11DA884C0F75D8F` |
| `Research/NativeFloorCameraTransport_20261115/wall-camera-basis-independent-review-v2.json` | `3FE1094207369DFF37CA0AFD395BC1BAF729D92DE3D46F8EF913BD2E78103883` |

重跑使用 `Tools~/Preview.ps1 -Action NativeWallCameraBasis -NativeWallCameraBasisInput <wall-camera-basis-input-v2.json> -CaptureOutput <fresh-directory>`，当前入口为新V2 checker；不会覆盖旧V1测试或原墙面scene。

正确墙/地板与真实角色的新组合、完整显示行序校准、自然Play及新HDR上的原Bloom/352重执行现已另行通过，见 [NativeWallFloorBasisStudy](NativeWallFloorBasisStudy.md)。该组合没有AO、DoF或cast，不替代这些后续Feature验收。

## 历史反射合同与失败结果

早期独立检查 `Tests~/ZMD_URP/Editor/EndfieldNativeFloorCameraTransportChecks.cs` 使用空的瞬态 scene、原始网格、全部原纹理 mip 和 raw CB。在观察结果之前固定了以下坐标变换：相机顶点 clip Y 乘 `_ProjectionParams.x`；本次 D3D11 离屏相机的实测值必须为 −1；调用原 PS 前将像素中心 Y 恢复为 `1600-y`；比较时仅对完整 camera raw 行顺序反转一次。没有搜索翻转、裁剪、缩放、颜色变换或误差掩码。该合同后来由原矩阵证据判为重复反射；以下结果保留，不重算覆盖。

实际 Unity 6000.3.15f1 / D3D11 / RTX4060 / Linear 运行完成 15 个 direct draw 和 17 个相机请求，共保存 32 张 RGBA32Float raw、524,288,000 分量。运行与保存控制通过；**相机材质数值对照仍为 FAIL**，两者不能合并成一个验收结论。

| 独立检查 | 结果 |
|---|---|
| 明确的负值 clear、投影符号、无新增 Renderer Feature | 通过 |
| 643,261 像素完整几何覆盖、CPU 半像素中心、相机 `H-y` 恢复 | 逐位一致 |
| 不恢复 PS Y 的负控 | 按预先规定的错误坐标拒绝 |
| 新 direct 对旧 Unity / 原 DXBC raster | 固定容差内全部通过 |
| 相机 54 的五个 MRT、87 的 motion RT1 | 固定 `2e-5 + 2e-5×abs(expected)` 内通过 |
| 相机 87 Clamp RT0 | 678 分量 / 668 像素超限 |
| 相机 87 Repeat RT0 | 20,092 分量 / 7,144 像素超限 |
| 九个正式 MRT 完整比较 | 147,456,000 分量中 20,770 超限，最大误差 `0.0054749846` |
| 原 Mesh.bounds 与 79 项源文件 | 保持不变 |

独立审计读取所有 raw，不以 checker 的 `passed` 字段代替像素比较。checker 的 `pixelParityAccepted`、`gameFrameParity`、`freeCameraValidated` 均保持 false。

## 历史采样诊断与规范限制

SDF 采样及其距离/梯度诊断数值完全相同（归一化后的 ddy 仍有正负零的 bit 差异）；原空间重建在固定容差内。87 Clamp 最终颜色与 base 样本的 6,791 个 bit 差异组件位置完全相同，分布在 4,407 像素。直接使用原 raw Tint `0.7911511659622192` 推导 `finalDelta = baseDelta × Tint`，残差最大 `5.55e-8`。这不是重新拟合颜色参数。

独立 native D3D11 实验先冻结协议，再对合成二次 UV 与原四顶点网格执行探针。在本次硬件与明确 sampler 状态下，原 `SampleBias(-1)` 与 `SampleGrad(coarseDx×0.5, coarseDy×0.5)` 全分量 bitwise 一致。相机 Y 反射会改变 quad 中 coarse 梯度的参考行；UV 插值本身的微差也需要单独测量。因此仅补 `ddy` 符号、或任意改为 fine 梯度，都不是已经验证的修复。

还必须保留一个规范限制：在 MIP_POINT sampler 下，D3D11 `lod` 指令的结果没有定义。因此旧探针的 CalculateLOD 数值只保留为诊断输出，**不能用它证明实际纹理选中了不同 mip**。正式 FAIL、base 采样差异与上述 native SampleGrad 控制结论均不依赖该指令。后续如需验证真实 mip 选择，应使用预先定义的各 mip 编码纹理与独立采样实验。

## 原始 authored state 与合成研究

原 Shader 与源 Material 解析后的 ForwardOnly authored 状态为 queue2000 / Opaque、One/Zero RGBA、LessEqual、ZWrite On、Cull Back；Opaque 来自 Material 的覆盖，Shader 本身的 RenderType 是 HGUnlitShader。HGBuffer 与 ForwardOnly 的 stencil ref/write mask 不同；不能直接把 HGRP stencil 位分配复制到 URP。原 SDF alpha 不构成把地板改成透明 Blend 的依据。原材质静态 `_BlendTint.a` 与捕获 raw CB 不同，继续使用捕获值。

Floor54/87 本身不直接采样地面阴影或 AO；ShadowPlane 是独立 draw。新合成候选应继续明确区分 Floor87 颜色、ShadowPlane 与 VisibilitySH，不用普通透明暗斑或 SSAO 代替后两者。原角色 cast shadows 继续关闭。

组合原墙、原 Floor87 与真实角色时使用全新的隔离 scene，明确记录受控 opaque 状态和本页正确 basis 的适用边界。首次旧反射合成及其 post profile 失败现场保留；修复后的新合成另存，不覆盖原默认预览、已保存 captured scene 或既有墙面 scene。单材质数值通过不等于组合遮挡、脚 AO、后期或最终还原自动通过。

## 本机复核入口

以下路径相对 `Tests~/ZMD_URP/`，原资产与 raw 只留在隔离目录。

| 证据 | SHA256 |
|---|---|
| `Research/NativeFloorCameraTransport_20261115/camera-transport-input-v1.json` | `2D199FC8249EB8358079BEFD7FD9419F61AA502873C07147CF70D08F7EF33559` |
| `Research/NativeFloorCameraTransport_20261115/camera-transport-independent-review-v1.json` | `0D7CEFE7165AF8C88A2150556DC9FA8EEC1E7DD2F0245533D313BE3815F81EDA` |
| `Research/NativeFloorCameraTransport_20261115/authored-state-audit-v1.json` | `04D0DA287C97091813F7A4BFFC9E471CB37A2B7E007A3ABBED98EAE369F6BDF2` |
| `Research/NativeFloorCameraTransport_20261115/gradient-mechanism-v1/observations.json` | `0C6542CF8B69B204C552C05472DC95166A65D817E17AFAE220B2B83E50BEACC2` |

旧失败结果目录为 `UnityProject/TestResults/NativeFloorCameraTransport-20261115-084730-766-v1/`，`NativeFloorCameraTransport` action只用于复现历史实验。当前正确路径为 `Tools~/Preview.ps1 -Action NativeFloorCameraBasis -NativeFloorCameraBasisInput <camera-basis-input-v1.json> -CaptureOutput <fresh-directory>`；数值验收仍须另外运行独立完整比较。

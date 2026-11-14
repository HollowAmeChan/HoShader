# 展示界面面罩投影：已捕获的场景阴影分支

2026-11-15。只分析用户已经保存的 EFMI FrameAnalysis；不操作游戏或触发新抓帧。本次发现纠正的是原生输入合同，不是最终整图还原验收。

## 原作并未整体禁止面罩投影

几何面罩是 `cloth_03_lod0`，1548 个顶点、4524 个索引，原材质 `M_actor_endminf_cloth_03`。`cloth_05_lod0` 则是 40 顶点的 overlay shadow card，两者不能混称。

两帧的原始面罩 ShadowCaster 确实执行：014558 的 event 22/31/40，014649 的 event 21/30/39。六次 draw 的全部索引和 POSITION 与当前恢复 FBX 精确对应；它们分别写入角色和附加光 shadow atlas。原材质也没有禁用 ShadowCaster。因此不能通过永久关闭面罩 cast 来解释原作效果。

## 展示页实际强制 scene R 为 1

| 抓帧后缀 | 普通 / Character Resolve event | PS b3 firstConstant / numConstants | ShadowData row34 | row35 |
| --- | --- | --- | --- | --- |
| 014558 | 73 / 74 | 9504 / 400 | `(1,2,.000434027781,6400)` | `(0,0,1,1)` |
| 014649 | 72 / 73 | 9488 / 400 | 同上 | 同上 |

这些是 Resolve 自身的实际绑定，不是把 Forward 上传但未读取的 row35 当作 opaque producer 证据。常量单位为 16 字节，四个窗口都从原始 pool 的 `firstConstant*16` 偏移独立读取并校验 SHA256。

普通 Resolve 原 PS SHA256 为 `5523BA1E0B229DF37BA45FD0941112C543CF3AF20EF634854AB1911FACBABD11`，Character Resolve 为 `1F30E122A6D9C3257FDC2CC3BDC2B72EF60F7D1926138F89DBD6962C7FA24C52`。两者的 `DirectionalShadowParams2.w >= .99` 分支直接取 `.z`，随后输出：

```text
sceneR = strength * (min(rawVisibility, 1) - 1) + 1
```

实测 `.w=1, .z=1, strength=1`，所以 scene R 严格为 1。Character Resolve 后面的角色 atlas G 仍独立计算，没有被这个分支清除。Face 的 R 影响 main cast，G 则经 CMM 等 mask 影响 material gates；原 Face 不包含能从 RG 中单独识别面罩 caster 的 ID。

原场景的“面罩参加角色/附加光投影”和“当前展示页不接收主场景投影条纹”因此并不矛盾。当前 URP adapter 将主阴影直接作为 scene R，是本次修正的明确输入差异。

## 最小包接口

`EndfieldIlluminationProfile.nativeForcedSceneShadow` 默认关闭。启用还需要有限的 `forcedSceneShadowVisibility` 和非空 `forcedSceneShadowEvidence`；Publisher 以保留外部 MPB 的方式发布 `_EndfieldForcedSceneShadow`，失效、禁用或移除 target 时清零。

- Opaque fallback 恢复原 producer 的 `min` 和 strength，之后保留原 Forward 的第二次 strength / CP1.z。
- HairT fallback 恢复它原程序内部的 raw visibility / 一次 strength / CP1.z，不误套 opaque 的二次 strength 或 `min`。
- 有效的原 opaque RG、完整 HairT RG 始终优先，不会被 fallback 覆盖。
- 独立角色 G 接口保留；没有原 atlas 时不制造有效 G、深度、identity 或 mask。
- 这个常量分支不需要 Renderer Feature。角色 atlas、屏幕分类和 G 的真实生产仍需要 HoURP 适配或独立渲染阶段。

隔离工程的 `EndfieldCapturedSceneShadow` 读取本机 `ProjectSettings/EndfieldCapturedSceneShadowInputs.json`，先核对证据报告、原 pool 及窗口 SHA256，再验证四个实际 Resolve 窗口的强制分支和一致值。它只向现有 Overview profile 补入该分支及 strength；不会将另一展示状态的 CP4、相机或整套 lighting 覆盖进来。没有 DTO 时保留原默认路径。

## 原始离线证据

本机忽略目录 `D:/ZMD_unpack/work/live_capture_20261114/shadow-next-review-20261115/`：

| 证据 | SHA256 |
| --- | --- |
| `shadow-next-review.json` | `C2D03F2FED6C750AECA40BE962406B28AECE5850BF20A67B0D34DF2F9FF37EA4` |
| `EndfieldCapturedSceneShadowInputs.json` | `5C34B2AAB393AAB15922ED09E472E611BFFFF32B08544004FFF22DC0C6B8599B` |
| 014558 Resolve ShadowData 窗口 | `BCD8FBFE251684FDE69E32C3604E11BBAAB2515D1432EBAD6B32AD971AAB5DF2` |
| 014649 Resolve ShadowData 窗口 | `4FB4004E36A83E3728529334B9148D10510940FEF4CB5FD91D25C83565F7834C` |

同目录 `audit_shadow_next_review.py` 可重算 Resolve 的输入和分支；`review_visor_source_capture.py` / `visor-source-capture.json` 单独保存六个 caster、overlay helper 的几何、atlas resource 身份和边界。原始资源和完整报告不分发进 UPM。

## 已执行的生产片元回归

`Tests~/ZMD_URP/UnityProject/TestResults/HairTShadowGpuChecks/20261114T190808642Z/hairt-shadow-gpu-checks.json` 的 SHA256 为 `C8D098C50072373BFD2048CC374DA3239391687171F326176455DE98BA060B12`。Unity 6000.3.15f1 / D3D11 / RTX4060 / Linear / 零自定义 Feature：46 项检查、28 次实际生产 ForwardLit 绘制通过，最大误差 `5.96046448e-8`，每次只有一个 render request、无非有限分量。

其中新增 12 次绘制覆盖非单位 strength/raw visibility/CP1.z、opaque 两次 strength 和 `min`、HairT 一次 strength 和无 `min`、两种原生 RG 优先级、partial-role G 保留，以及真实 Face 入口的 cast/G 分离；17 项发布生命周期检查覆盖默认关闭、缺证据、NaN/Infinity、清除、移除 target、禁用及外部 MPB 保留。独立 Python 按实际输入重算这 12 个结果，不读取 C# checks.expected，最大误差 `4.26918267e-8`。

以上是受控原生消费者和发布验证；实际角色图像另以固定姿态对照记录，不并入这些断言计数。

## 实际角色固定姿态对照

`Tests~/ZMD_URP/UnityProject/TestResults/ForcedSceneShadow-20261115-032523/forced-scene-shadow-preview.json`（SHA256 `10474FBFCE8689F66AACA5A93360DA1962F94E92A83584A46869CB65FDBECD7A`）完成10组真实模型绘制，包含 portrait A/B/C/D、Debug9 A/B、Debug17 A/B 和保存相机 A/B。每组仅1次请求，相机、已保存姿态、可见性、receive 状态不变；结束后原始文件、profile、renderer/index MPB、相机及场景清洁状态均恢复。

独立解码10份 RGBA32F、逐份重算2451个冻结输入文件，并直接比较数组的报告为同目录 `independent-readback.json`（SHA256 `8D4034DDEF5C8018047C8EF6117AB8C82A216F6B04C094DA29682A40F382A608`）。没有将 C# 的 comparison 字段当作独立预期：

| 对照 | 实际观察 |
| --- | --- |
| A：原 URP scene fallback；B：捕获的 forced branch；面罩均可见且投射 | 脸部原有大条纹消失；全图 mean RGB 差 `.006684004637`，固定 face-bounds ROI 为 `.02648723051` |
| B 与 C：forced branch 均开启，仅 C 关闭面罩 cast | 全幅 RGBA32F 逐字节相同；不是靠隐藏面罩获得该结果 |
| Debug9 A/B：原 URP 主光 shadowAttenuation 的可见输出 | 全幅逐字节相同，证明本分支没有通过更改原始 URP 阴影输出来消除条纹 |
| Debug17 A/B：原生材质最终 cast gate | 有差异，与 R 的消费路径变化一致 |

图像联排为同目录 `face-shadow-contact-sheet.png`。ROI 是面部 renderer bounds 的投影，包含面罩/头发/背景，不能当作纯皮肤 mask。姿态的一致性由运行时 hash 检查，保存文件未逐组导出全部 transform payload；独立审计只复核其 hash 一致性。请求后 shadowmap 全局观察为 unavailable/UnityBlack，不能把它当作已保存的真实 atlas 像素。实际查看 PNG 与 raw 对照只证明本次输入修正的局部效果，不证明原游戏整图一致。

## 2026-11-15 优先级调整：暂停投射阴影

用户明确要求先集中贴图、全部有效通道、颜色和常规材质效果。后续预览可统一关闭实时投射阴影；原生 ShadowCaster pass 与本次输入接口保留，之前的 cast-on 对照和失败记录不覆盖。此项是预览阶段的工作取舍，不是对原作投射状态的修改结论。

恢复阴影阶段的待办：角色 atlas / receiver identity / G resolve；Face CMM.G/B 与 camera gate 的实际接收；normal bias / 过滤 / caster Cull；punctual shadow；cloth05 overlay card；原预深度和 pass 顺序；与原游戏同帧画面对照。优先评估 HoCharacterShadow/HoCharacterSpecialization 的适配，不能将原始 Ho RTShadow 直接绑定成 native RG。常量 forced scene 分支本身不需要 Feature，完整角色阴影生产链需要独立调度或现有 Feature 适配。

## 保留的未完成项

角色 G 的 atlas/receiver identity、法线 bias、过滤和 overlay shadow card 仍需生产者；原始资源的 caster Cull Off 与 URP adapter、附加光的实际剔除和角色阴影选择也仍待处理。已有帧没有 shadowmap 像素、post-VS 或完整 raster state descriptor。恢复本分支、消除当前大条纹或受控 GPU 检查通过，均不构成完整阴影或同帧图像验收。

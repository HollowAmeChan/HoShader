# Shadow Ramp 与旧材质恢复

本轮使用 HoShader LWGUI 1.41.1。所有 Main 折叠默认关闭；缺少兼容版本的框架时使用 Unity 原生属性列表，材质校验仍在各包常驻 Editor 程序集中运行。

## 资源与编辑

`ShadowRamp` 保留 LWGUI 的预览、选择、Create、Clone、Edit、Save 和 Discard。新建资源使用四条 Unity AnimationCurve 与线性 RGBAHalf Texture2D 子资产，材质只引用纹理。编辑和 Undo 重烘焙同一个子资产，保持 GUID/localID；不把半精度曲线转存为 PNG8。

- **Color**：新建默认格式，沿用各 Shader 的原生颜色/可见度 Ramp 语义。Cloth、Hair、Skin 的原生采样约定保留。
- **Weights**：恢复材质使用的响应格式，R/G/B 分别为三路受光权重，A 为边界权重。它们是权重曲线，不是最终阴影 RGB。独立法线、Receive、AO 与空间贴图在运行时确定各路坐标，再组合已恢复的颜色。没有恢复旧的 border/blur 材质参数或三段面板。

Weights 始终按端点烘焙/采样；Clone 保留格式，Create 从原生 Color 格式开始。选择普通颜色预设会恢复该家族的原生模型。纹理内部稳定名称 `HoShadowResponse.Weights` 是跨独立包的格式契约，不能手动改名。

Weights 模式有单独的 Response Enabled 开关。原先关闭阴影的材质初始为关闭；编辑中性预设的克隆时，可以显式启用该响应。该开关不增加 Shader keyword。

现有 PNG 预设默认只读，Clone 后成为可编辑曲线。Hair 的三张、Skin 的两张原生 Ramp，以及商业 Skin 的九张二维色板继续保留。二维色板使用独立选择器，保留 RGB16 与 `HoShader.SkinURP.sRGB16` 标记，不能当作一维 Ramp 克隆。商业 Skin 的 RHalf 曲线仍归属于原材质，不因选择预设而换掉其 localID。

选择器同时收录该家族注册的预设目录及当前 Ramp 所在目录。Clone 优先保存到当前资源旁边；Save 对话框允许选择其他 Assets 目录，不强制集中摆放，也不复制每个材质的同一模式。

## 恢复边界与归属

恢复输入来自原迁移事务中保存的有效 Shader 参数和原材质字节备份，不从转换后的首段 Tint 反推。规范化计划包含源/目标 GUID、文件和 meta SHA、原 Shader 及阴影数学 Include SHA、纹理 GUID/localID、目录归属与去重关系。

本批数据为 167 个原材质、173 个目标；132 个目标原先开启阴影，41 个原先关闭。开启的材质共有 43 种权重形状；按角色纹理目录归属去重为 66 份。关闭的材质使用三个实际被引用的包内共享中性预设。

角色曲线保存在原 Mat/MAT/Materials 对应的 Tex/TEX/Textures 下的 `ShadowRamps`；原来平铺的资源保持原归属目录。每份曲线旁的 `.asset.recipe.json` 保存形状、使用者、原阴影/AO 输入和来源 SHA。空间颜色、SDF、Strength/Receive/AO Mask 继续引用原文件，不重采样或更换导入编码。包内中性预设为原生 Texture2D 资产，不携带角色私人来源数据。

恢复只替换主光 diffuse 的阴影响应；Specular、附加光、GI 与其余 Ho 功能保留各家族的现有实现。环境过渡采用当前家族 GI，并未重新引入旧 lilToon 的 Toon SH/APV 光色分解。Hair 的接收端保持该家族当前支持的 URP 阴影能力。本次不宣称整个旧 Forward 输出逐像素相同。

连续过渡保存精确的分段线性 AnimationCurve。尖锐模式使用最多 16384 个采样；硬阶跃和约 0.0001 宽的过渡仍受双线性 LUT 分辨率影响。硬边附近最大权重误差必须单列，不能用平均误差隐藏。旧三段颜色为普通非 HDR Color，恢复时复制原值，由 Unity 执行原有线性颜色转换。

## 事务验证

恢复器在 HoUnityTools 的可选 LWGUI Editor 程序集中，只有显式调用时运行。Preview 检查完整输入和输出冲突；Apply 先备份所有目标 `.mat`/`.meta`，再创建曲线并绑定。除 Ramp、响应输入及由 Ramp 派生的 `_UseRamp` 外，比较材质的有效属性、未知旧字段、队列、关键词、Pass 与变体归属。异常时回滚整批原材质字节。

Verify 在新 Editor 进程中检查资源 SHA、材质 SHA、GUID/localID、Shader 依赖和全部导入输入。Restore 必须先通过整批原备份与目标检查；如果用户之后编辑过材质或曲线，会拒绝覆盖。Restore 只恢复材质，保留已生成曲线，避免删除后来被复用的资源。

Effect 的原三段公式与 lilToon 不同，使用独立的 `HoEffectShadowLutMigration`，不套用上述权重求值器。其资源集中在 `Assets/HoShadowCurves/Effect/Tex`，由原有四曲线资产提供器接入同一 LWGUI 编辑入口。

## 2026-11-26 生产结果

173 个恢复目标与 17 个 Effect 材质均已 Apply，并在新 Unity 6000.3.15f1 进程中 Verify。实际目录选择器发现 66 个角色 Ramp 与 17 个 Effect 曲线；旧 17 个未绑定预览副本通过引用及资源 SHA 检查后清除。

独立 Python 核验覆盖全部 69 张恢复 LUT、396336 个 texel 和 1585344 个半精度分量；烘焙值与解析参考的最大绝对误差为 0.00024421。硬阶跃与极窄过渡的采样邻域误差单独记录，不混作全域误差保证。四份运行时 helper 字节相同。

完整材质范围核对覆盖 1421 个 `.mat` 和 1421 个 `.meta`：仅计划中的 190 个材质改变，另外 1231 个材质逐字节不变；全部材质 meta 逐字节不变，无新增或丢失的材质。空间纹理仍引用原有 GUID。

验证包括：13 个真实 Inspector 的 10647 次断言；LWGUI 核心 76 项；商业 Skin 曲线与二维色板；五个恢复家族的真实 URP 像素检查与独立解析参考；带 Material Variant 的 8 目标事务、损坏备份拒写和跨进程精确恢复；卸掉/恢复 LWGUI 后持久纹理的 GUID/localID 与画面一致。

额外光单独经过 54 条真实像素检查，覆盖 Forward 与 Forward+：主光和 GI 关闭时，Cloth/Hair 的黑白权重 LUT 交换不改变点灯输出；Cloth 的原生颜色 Ramp 仍按原逻辑影响额外光。恢复权重不会被误读为额外光的 RGB 颜色。

生产事务及完整备份：`D:/Temp/ho-shadow-recovery-production-20261126/backup-final` 与 `effect-backup`。修复额外光采样后，先完整 Restore 原材质，再通过资源 SHA 和原计划检查复用原曲线重新 Apply；没有重新分配任何 Ramp GUID。工程级核对：同目录 `scope-final.json`；全部烘焙核对：`D:/Temp/ho-shadow-ramp-independent-bakes-production-20261126.json`。这些是本机验证证据；角色资产旁的配方与持久曲线随工程保存。

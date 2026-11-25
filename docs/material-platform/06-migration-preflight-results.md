# 阶段四 A：迁移前置结果

2026-11-26。用户确定的边界保持：UI 契约级共享；Hair 独立，Skin 包同时持有 Skin/Eye；透明衣料和配件归 Cloth，环境透明件归 Environment。没有新增 Common UPM、共用 GUI 基类或材质族间依赖。

## 已完成的入口与代码

- `migration/scan_project.py` 读取当前声明与保存项，构建槽位／Prefab 覆盖／模型重映射，生成暂定映射和原始字节备份。9 个边界检查通过。
- HoUnityTools 的 `HoNativeMaterialReferenceAudit` 补充实际 AssetDatabase、模型默认 Renderer 槽、导入子资产／fileID、Prefab 继承、PreviewScene 和原生 AnimationClip 绑定。报告区分持久身份与非持久对象，CLI 遇到审计异常失败。复核工具独立于材质 UPM。
- Cloth/Hair 补齐有消费者的旧物体单位描边、近距响应、宽度／偏移遮罩、顶点/GD 方向与宽度、安全回退，以及各自独立的表面／描边 Stencil。像素模式与中性默认值保留。细节及局限见两包 `Documentation~/OutlineCompatibility.md`。
- Skin 增加独立 Coverage R 裁切、光滑度图；Skin/Eye 增加最小 RGBA 发光、主色影响和必要表面 Stencil。保留原 AO 通道含义，发光与主色的 HDR/线性规则分别记录。
- Ho RT/RTDI/RTGI 不再包含旧材质包 HLSL，显式消费五种专职 Shader 的数值与裁切合同。保留迁移期有界旧输入识别。Tension 使用已有 GeometryData，按实例传递槽位；各族顶点法线与 TBN 按真实 raster 实现匹配。
- PMX 新增 Specialized profile 2 和逐槽家族；已有 0/1 不静默升级。真正新导入才默认 2。`Audit/Apply/Restore` 验证 GUID、SHA、外部重映射和生成 fileID，有外部备份与失败回滚。Hair 透明度映射至 Opacity，裁切按实际覆盖派生纹理；Skin/Eye 生成独立线性 Coverage R。

PMX API 管的是导入生成路径，尚不转换已关联的外部 `.mat`。外部材质的事务、逐字段决策、共享材质派生和动画策略见 [转换器设计](migration/ExternalMaterialConverter.md)。

## 生产工程的真实引用

原生审计在 BREAK_URP 的现有包和导入设置下执行，输出工程之外；场景只通过 PreviewScene 读取并关闭。没有保存材质、场景、Prefab、导入器或 Packages 配置。

| 原生核对项 | 结果 |
| --- | --- |
| 唯一材质 | 1,689 |
| 旧 lilToon Shader 材质 | 168：Assets 原清单 167 + HoURP 默认 Lit 1 |
| 导入子资产中旧 lilToon 材质 | 0；已实际枚举，不由缺少文本引用推断 |
| Renderer 槽 | 7,263，其中 1,482 来自模型默认 Renderer |
| 模型／外部材质重映射 | 931／1,200 |
| 场景／Prefab | 100／68，含实际内嵌包 |
| 原生 AnimationClip／材质曲线 | 3,069／0，包含导入模型的 clip |
| 审计异常／非持久材质 | 0／0 |
| 既存缺失 Shader 材质 | 12，单独列入报告，不能冒充本轮引入或已修复 |

完整证据在 `D:/Temp/ho-specialized-upm-stage4a-20261126/`：`native-production-audit-v2.json`、`native-production-audit-v2.log`、`post-native-production-hash-verification.json`。428 个受保护文件哈希无变化，生产工程完整 Git status 字节与阶段开始完全一致（174 修改、363 删除、309 未跟踪均为既存状态）。

发现 HoURP 的 `Runtime/Materials/Lit.mat` 在本阶段之前已有未提交修改，并引用旧 Shader；8 个容器的 13 个槽实际使用它。已额外备份 `.mat/.meta` 到 `urp-default-original.zip` 并记录 SHA；本阶段没有覆盖它。后续需显式安排这些消费者及管线默认材质，不能仅处理 Assets 中 167 个文件就卸载旧包。

初始文本清单有 72 个角色未归属；原生复核提供新增候选及逐槽证据，结果保存在 `native-role-review.json/.md`，并不覆盖原始 CSV／ZIP。WTD Head、跨多个模型的“新建材质”和 UV7 必须按真实槽拆分家族：保留明确主用途的原 GUID，为其它用途建立派生材质和定向重绑定，不能全局套一个 Shader。

v2 复核在这 72 项中为 50 项新增候选（Cloth 32、Skin 8、Environment 8、Hair 2），22 项仍未知，其中 10 项没有原生槽。WTD Head 有 174 条槽，“新建材质”有 44 条跨家族槽，UV7 有 12 条混合槽；模型默认槽与场景使用分别保留，不能把它们当作不相干的重复项删除。所有候选仍为 `readyToApply=false`。

## 验证范围

| 检查 | 已验证结果 |
| --- | --- |
| 七包契约与依赖检查 | 通过；本轮另增加 Stencil 默认值／Pass 作用域检查 |
| 合同／清单边界 | 5 + 9 项 Python 检查通过 |
| 原生审计器 fixture | 17 项通过，包含模型默认槽、未被 Renderer 使用的跨包 remap 目标、非持久材质身份，以及原始资产／meta 哈希不变 |
| Cloth/Hair 描边与 Stencil | Stock URP、无 lilToon，D3D11/D3D12 GPU 通过；双语实际入口 Cloth 29 / Hair 28 项通过；4 项静态核查通过 |
| Skin/Eye 新表面输入 | Stock URP、无 lilToon，D3D11 216 / D3D12 214 项通过 |
| Skin/Eye Stencil | D3D11 118 / D3D12 115 项实际写入／合成检查通过 |
| 原有 Skin/Eye 回归 | D3D11 默认值、Undo、透明、捕获与描边通过；D3D12 新输入／默认值／Undo 通过 |
| RT 专职适配 | 全新物理工程无旧材质包、实际 Linear D3D12，PBR、alpha、发光、Tension、原生 visibility 与 RTDI 通过 |
| Raster/DXR 法线 | 120 个实际 HoSurfaceBuffer/DXR 对照样本通过，覆盖五族、非均匀缩放、镜像、正背面及变化切线 |
| RT 历史状态 | Environment normal/emission 和 Tension 仅改关键字的派生状态也进入签名，专用断言通过 |
| 活跃管线测试 | 39/39、0 跳过；provider 19 与材质集成 20 已用 Category 区分 |
| PMX 专职入口 | 无 lilToon 隔离工程 27 项，另 Hair Forward/DepthOnly 6 项 GPU 检查通过 |

Ho 管线实现提交 `77e284ad`。关键完整复测日志为 `rt-clean-final.log`，含专职测试及 120 个法线样本标记；各包 GPU 日志、PMX JSON/XML 和原始备份保留在上述临时证据目录及各包验证文档列出的路径。

既存 D3D12 Eye 捕获辅助附件清零断言失败，已用精确基线 `4e2f0a8` 复现：主色正确，辅助附件残留上一项。没有把该旧套件标为全通过。描边 capture 测试自身另补独立清屏 sentinel，修复后两个 API 的全部原断言通过。

## 下一阶段的具体边界

生产 167 个外部材质尚未替换，旧包仍安装。下一阶段先形成可检查的外部材质预览／逐项字段决策，再按代表对象和家族应用、校验重载及回退。必须处理上述共享槽与 HoURP 默认材质，才能达到卸载门槛。

新模型有意专用化，旧装饰和光照控制不会自动全部复刻。旧透明描边、描边颜色图／照明响应、局部零宽删除、Skin 物体描边换算、HSVG、AO remap、MatCap/rim/backlight/SSS 风格差异、F0 范围及 TwoPassTransparent 都已有具体记录；需要选择保留、变换、烘焙或明确采用新模型，不能以同名字段直接复制后声称等价。新包输入只按真实消费者增加。

# HoShader 研发资料

[当前功能手册](../Documentation~/index.md) · [AI 任务入口](../AGENTS.md) · [主线仓库目录约定](https://github.com/HollowAmeChan/HoUnityTools/blob/master/docs/repository-layout.md)

这里收录实现依据、试验设计、验收与历史。包内 `Documentation~` 维护当前参数、接入条件和用户能看到的结果。方案里的计划、采样数据及历史路径按记录时的环境解释。

## 渲染、舞台与公共工具

| 方向 | 方案与证据 |
| --- | --- |
| HoUrpExtension | [架构与扩展方法](HoUrpExtension/README.md) · [后处理计划与进度](HoUrpExtension/PostPlan.md) · [隔离验证](HoUrpExtension/Validation.md) · [渲染入口调整记录](work/HoUrpExtension/RendererNotes.md) |
| HoLive 动作 | [局部编辑、关节误差与回放验证](HoLive/Motion.md) · [动作处理手册](../HoLive/Documentation~/Motion.md) |
| HoLive | [舞台能力的兼容性评审](HoUrpExtension/README.md#舞台能力的兼容性评审) · [第一轮校光](../HoLive/Documentation~/Rendering.md#新舞台的第一轮校光) · [批处理测试](../HoLive/Tests~/README.md) · [布景样例](../HoLive/Samples~/Automation/README.md) · [编排 Schema](../HoLive/Documentation~/HoLiveCue.schema.json) |
| 材质平台 | [契约与检查器](material-platform/README.md) · [公共接口](material-platform/01-common-contract.md) · [表面参数审查](material-platform/14-surface-shading-parameter-review.md) · [三段阴影](material-platform/15-three-band-shadow.md) |
| 着色库与菜单 | [函数库同步](material-platform/16-shader-function-library.md) · [Pass 编码](material-platform/17-ho-pass-encoding.md) · [Shader 菜单](shader-menu/README.md) · [阴影编译成本](material-platform/19-ho-shadow-compile-cost.md) |
| LWGUI | [采用记录](material-platform/11-lwgui-adoption.md) · [分支维护](../LWGUI/FORK.md) · [Inspector 检查](work/LWGUI/InspectorChecks.md) |

## 各材质的设计与验证

| 材质 | 研发记录 |
| --- | --- |
| Cloth | [范围](material-platform/02-cloth-scope.md) · [描边兼容](work/Cloth_URP/OutlineCompatibility.md) · [验收](work/Cloth_URP/Validation.md) |
| Hair | [Rim 线索](hair-urp/01-研究边界与终末地Rim线索.md) · [实施方案](work/Hair_URP/ImplementationPlan.md) · [执行与验收](work/Hair_URP/ExecutionPlan.md) · [刘海](work/Hair_URP/FringeOutline.md) · [描边兼容](work/Hair_URP/OutlineCompatibility.md) · [验证记录](work/Hair_URP/Validation.md) |
| Skin / Eye | [风格化皮肤实施方案](work/Skin_URP/ImplementationPlan.md) · [旧材质迁移](work/Skin_URP/MaterialMigrationNotes.md) |
| Environment | [场景迁移记录](work/Environment_URP/Migration.md) |
| Fuzz | [原型验证](work/Fur_URP/Fuzz_URP.md) · [技术规划](work/Fur_URP/Fur_URP_Plan.md) · [参考实现](work/Fur_URP/Reference_Implementations.md) · [面板架构](work/Fur_URP/Shader_and_UI_Architecture.md) · [Shell 与 Fin 资产](work/Fur_URP/Shell_Fin_Hybrid_Assets.md) · [离线毛发](work/Fur_URP/DCC_and_Offline_Fur.md) |
| Effect | [URP 验证](../Effect_URP/Tests~/README.md) · [Built-in 验证](work/Effect_BIRP/Validation.md) |
| Skin Commercial | [Native 资源生命周期](work/Skin_URP_Commercial/Validation.md) · 下方的两级 LUT 研究 |

### 两级 LUT 皮肤研究

1. [定位与组分](skin-urp/01-皮肤材质计划.md) · [参考实现](skin-urp/02-参考实现研究.md) · [实现与验收](skin-urp/03-实现组织与验收.md)
2. [两级 LUT 与阴影输入](skin-urp/04-两级LUT与阴影输入.md) · [原型验证](skin-urp/05-两级LUT原型与验证.md) · [材质子资源与预制色表](skin-urp/06-阴影模块与预制色表.md)
3. [双瓣高光与油脂](skin-urp/07-双瓣高光与油脂.md) · [厚度接口](skin-urp/08-厚度接口与基础版边界.md) · [Rim 与 RimShade](skin-urp/09-Rim与RimShade.md)
4. [低饱和配色](skin-urp/10-低饱和配色预设.md) · [LUT 色带与精度](skin-urp/11-LUT色带与精度.md)

## 交付前检查

- 从仓库根运行 `python -m unittest discover -s .github/tests -v`。手册和图片须已纳入 Git。仓库手册可跨模块引用，各模块随包文档的相对链接限定在本包。
- [发布工作流](../.github/workflows/release.yml)列出本地化、材质契约、三段阴影、菜单、着色库和扩展包的专项检查。[发布规则](../.github/RELEASING.md)说明打包来源、标签和安装校验。
- 记录版本、Renderer、相机、图形 API 和复现条件。明确区分源码检查、独立工程导入、实机画面对照和性能测量。结论稳定后同步模块手册、仓库选型页和技能。

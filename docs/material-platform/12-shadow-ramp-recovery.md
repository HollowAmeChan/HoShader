# Native Ramp 与历史资产

公共阴影响应已恢复为原 lilToon 的三段参数，现行输入、默认值和数学模型见 [三段阴影契约](15-three-band-shadow.md)。Cloth、Hair、Environment、Effect 和 Fur 不再通过颜色 Ramp 或迁移权重纹理决定三段颜色；Skin/Eye/Commercial 的 ThreeBand 分支也没有此依赖。

## 仍在使用的 Native 资源

Stylized Skin 的 Native Ramp 和 Commercial Skin 的标量曲线、二维配色 Palette 由各自的 Native 模式使用。Stylized Skin 的面部 SDF 提供主光明暗坐标，可搭配 Native 或 ThreeBand。Eye 的 Native 模型保留自身配色，不额外增加 Ramp 槽位。

LWGUI 继续提供 Native 曲线预览、选择、Create、Clone、Edit、Save 和 Discard。曲线使用 Unity AnimationCurve；保存保持纹理子资产的 GUID/localID。包内预设保持只读，编辑前显式复制到可写的 Assets 目录。共享一个资源的材质会共同响应其编辑，复制资源后可独立调整。Commercial 的二维 Palette 不作为一维曲线编辑。

## 已迁移资源

之前的权重 Ramp、Effect RGB 曲线和来源 recipe 作为创作来源保留，三段响应改为材质上的显式参数，不再按纹理名称自动切换兼容分支。恢复优先使用当前保存的材质值与曲线编辑；只有与现有曲线相符的原始配方才用于还原分界、柔化等参数。

已关闭且没有创作数据的中性预设恢复原始三段阈值，保持关闭；不会把常白权重烘成以后无法正常调节的全零分界。普通三段模型不能完整表达任意 RGB 曲线、SoftLight 混合及被删除的通用 SDF/Flat/BlurMask/LOD 分支，迁移报告必须列出这些变化。

一次性清单、恢复和批量迁移脚本不作为 UPM 功能。原材质、纹理、曲线及 recipe 在工程外备份，验证材质 GUID、继承关系、独立 AO 输入和无关值后再应用。现有曲线资产及其序列化脚本不能在仍有引用时删除；Native Skin/Commercial 资源继续正常使用。

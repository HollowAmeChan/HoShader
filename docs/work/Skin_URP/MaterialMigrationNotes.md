# Skin 贴图迁移记录

下列原始样本名和迁移结论来自 `Skin_URP/Documentation~/TextureAuthoring.md` 末节，供追溯特定素材。通用规则见[当前贴图指南](../../../Skin_URP/Documentation~/TextureAuthoring.md)。

## 裁切、光滑度贴图与自发光

Skin 默认仍为不透明，光滑度无图默认 0.42，自发光关闭。启用 `_AlphaClip` 后，Forward、Shadow、Depth、DepthNormals、所有 Ho 通道和倒壳共用同一个裁切值。默认使用 `_BaseMap.a * _BaseColor.a`。设 `_AlphaSource = 1` 可继续用旧的线性 `_CoverageMap.r * _BaseColor.a`。两种输入均使用 BaseMap 的 UV0/ST。`SkinMaterialUtility.SyncMaterial` 是脚本赋值后的公共同步入口，负责裁切关键字、RenderType、默认渲染队列及贴图指派标记；原有自定义队列保留。

Skin `_SmoothnessMap` 为线性 R，使用独立原始 UV0/ST。指定贴图时使用 `saturate(R * _SmoothnessMapScale)`，倍率默认 1；清空贴图恢复 `_Smoothness` 标量，原标量值不会被改写。迁移 lilToon 时，有图把旧 `_Smoothness` 复制到新贴图倍率（包括旧值 0），无图复制标量。旧的主色 ST 与贴图 ST 串联，需要合成为新贴图 ST：`newScale = mainScale * mapScale`、`newOffset = mainOffset * mapScale + mapOffset`。Hiro Body、WTD Head/HeadAddons、Alue FACE1/FACE_2p 使用此路径。

Skin 与 Eye 的自发光共用语义、独立实现。`_UseEmission` 开关；`_EmissionMap` 使用独立原始 UV0/ST；`_EmissionColor.rgb` 为 HDR 辐射颜色，贴图 A 和颜色 A 都是权重。设 `e = map * color`，最终为 `e.rgb * e.a * lerp(1, evaluatedAlbedo, _EmissionMainStrength)`。自发光在光照、AO 倍率之外相加，随后参与雾；Ho 表面 emission RGB 为同一辐射值，A=1 表示有效写入。Eye 透明仍在完整着色后进行预乘。不要用黑色的颜色 Alpha 意外清掉发光，例如 Hiro Eye 旧颜色 A=0 应保留零发光。

迁移审计中的 11 个已启用发光源均为 UV0、无滚动/闪烁/渐变、Add 模式，旧 Blend=1。NGT Eye/Face 与其重复项、EyeBlue、Hiro Eye/Eyebrow 可直接复制发光 RGBA、颜色及 ST。Alue CLOTHES（由 Cloth 消费）及 FACE1/FACE_2p 还有独立 blend mask，应把旧 mask 的 **RGBA** 逐通道乘入新 RGBA 贴图；FACE1/FACE_2p 的 `_EmissionMainStrength=0.25` 保持为运行时参数，不能把当前底色烘焙进图。只有确认输入静态、UV/ST 可合成且没有相关动画曲线、脚本覆盖后才允许此 mask 烘焙；不满足条件必须标明 bake-required/unsupported。新模块不提供 UV1/2/3、非加法混合、独立动态遮罩、闪烁/滚动/渐变；不能静默丢弃这些语义。

Skin 裁切为二值阈值，不提供旧 `_AlphaToMask` 的 MSAA 边缘平滑。Skin/Eye 的 BaseColor 是普通颜色属性，在线性工程中由 Unity 将保存的 RGB 转为线性；HDR EmissionColor 已是线性辐射值。迁移或 RT 镜像不要将二者不加区分地重复转换。

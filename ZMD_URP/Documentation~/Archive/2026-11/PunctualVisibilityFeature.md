# 正式逐灯 visibility 与 Hair Rim 深度

2026-11-15。`Runtime/Universal/EndfieldPunctualVisibilityRendererFeature.cs` 接入同一套 `HoShader/Endfield/URP/Character` 消费者，不新增材质家族，不改原灯值、衰减、NPR 参数或 CMM 公式。

## 可直接挂接的策略

将 `EndfieldPunctualVisibilityRendererFeature` 添加到实际相机所用的 URP Renderer Data。使用 URP 17 RenderGraph；`settings.occlusion = NoCastOcclusion`、`settings.publishCameraDepth = true` 为默认值。相机要求 perspective、非 XR、完整 viewport、固定分辨率 Game base camera；可选支持 perspective SceneView。

```csharp
var feature = ScriptableObject.CreateInstance<EndfieldPunctualVisibilityRendererFeature>();
feature.name = "Endfield Punctual Visibility";
feature.settings.occlusion = EndfieldPunctualVisibilityRendererFeature.OcclusionMode.NoCastOcclusion;
feature.settings.publishCameraDepth = true;
rendererData.rendererFeatures.Add(feature);
rendererData.SetDirty();
// 编辑器内还应将 feature 保存为 rendererData 的 subasset。
punctualPublisher.disableRimShadowOcclusionForPreview = false;
```

`NoCastOcclusion` 是明确的空遮挡几何策略。每个相机在 `BeforeRenderingOpaques` 真实创建并逐层清除一个 1×1×32 linear UNorm array，所有稳定 source-light slice 输出 visibility=1。这个策略空间恒定，因此 1×1 每层不会丢失信息。32 层覆盖 publisher 全部可能的稳定索引，priority / 相机距离排序不会改变 slice 身份。材质仍查询原来的 visibility 资源并执行原距离、spot cone、Rim normal/projection 等 eligibility；没有改写 `requiresShadow`，没有走 preview metadata bypass。

投射关闭仅指此 Feature 的 punctual occluder set，不自动改变 directional shadow 或 Renderer.shadowCastingMode。若场景选择暂缓全部投射，应由场景配置明确关闭对应 renderer/light 的投射。原游戏逐灯 atlas、shadow strength、filtering、cookie 与复杂 receiver 选择尚未实现；此策略不声明原阴影等价。

## Hair 深度不是白色代用品

不透明 Hair Rim 还查询偏移位置的当前相机 raw depth。Feature 使用 `ConfigureInput(Depth)` 要求 URP 在 opaque 前提供 prepass depth，声明 `cameraDepthTexture` 的 RenderGraph 读取并发布到 `_EndfieldPunctualCameraDepth`。它同时按相机 near/far 与平台 reversed-Z 计算 `_EndfieldPunctualDepthZBufferParams`，发布与相机 target descriptor 匹配的 `_EndfieldPunctualScreenParams`。

这会使用各材质实际启用的 DepthOnly / depth-normals 路径；不静默更改原材质 disabled pass。当前 opaque Hair 的 DepthOnly 启用；HairT 的 source-disabled DepthOnly 保持不变，且其逐灯 Rim 本身不要求 opaque Hair 的深度样本。没有有效 depth 时只将 resources.y=0，不用白纹理伪造深度。

每相机开始和结束均只清除 punctual 资源有效位及对应深度常量。其它 shadow/GI/外部资源不会被清除。后续不带本 Feature 的 renderer 不会继承上一相机的有效标记。原生 full-role shadow 等其它 producer 保持独立。

## 观测与图内接入

`EndfieldPunctualVisibilityProduct` 提供本图 `Visibility` / `CameraDepth` handles、CameraInstanceId、SliceCount 及 HasCastOcclusion=false。额外 graph consumer 须显式声明读取。Feature 的 `LastExecutedCameraInstanceId`、`LastExecutedFrame`、`LastExecutedSliceCount`、`LastExecutedDepthValid` 和 `LastPublicationStatus` 仅在实际执行回调后更新，可用于核对场景是否真正走到了 producer；不要只检查资源创建或 feature 在列表里。

## 本轮静态核查范围

使用本机 Unity 6000.3.15f1 和 URP17 实际 managed DLL 独立编译新 Feature 与原 Publisher/ExternalInputs/PropertyBlocks，0 warning、0 error。未启动 Unity、GPU 或桌面，尚无本轮真实 RenderGraph 执行及视觉验收。

对正式保存材质的 CMM 已核对：`_SDFMask` 与兼容 `_FaceColorMask` 均绑定 `T_actor_common_female_face_01_cm_M`，原始 BC7 / linear、256×256、9 mip、87,408 bytes，asset 内原始块与 source payload / manifest SHA256 完全相同。此前 2026-11-14 的 before-first-draw 记录也含同一纹理；该历史记录不充当本轮执行证据。可复现核查脚本及 JSON 位于隔离研究目录 `Tests~/ZMD_URP/Research/WarfarinStudioReference_20261115/MaterialAgent/audit_formal_inputs.py` 和 `formal-cmm-input-audit.json`。

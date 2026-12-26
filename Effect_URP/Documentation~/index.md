# Effect URP · 材质合成与舞台显示

**`Ho/Effect/URP/Layered Toon`** · `com.hoshader.effect-urp` · [参数清单](MaterialContract.json) · [材质选型](https://github.com/HollowAmeChan/HoShader/blob/main/Documentation~/materials.md)

同包四个 Shader 分别承担网格合成、画面展示、灯面发光和信号生成。舞台组件使用 `HoShader.EffectURP.Runtime`，自定义程序集引用该程序集并导入 `HoShader.EffectURP`。

| `Ho/Effect/URP/` 下的入口 | 输入 | 输出与控制 |
| --- | --- | --- |
| [Layered Toon](LayeredToon.md) | 五层颜色与遮罩，网格 UV、窗口、三平面、投射盒或 MatCap | 合成颜色、覆盖、三阶阴影、轮廓和模板。材质可独立运行 |
| [Stage Screen](StageScreen.md) | 图像、机位、视频或节目回授 | 画幅适配、LED、灯管、CRT、曝光和逐屏增益。`HoStageScreen` 管理画源 |
| [Stage Marquee](StageLighting.md) | UV0 灯面，UV1 相位和握柄长度，秒数、BPM 或灯珠位图 | 灯带追逐、脉冲、应援棒摆动、单个网格至多 32 颗独立灯珠 |
| [Stage Signal](StageLighting.md) | `_Pattern` 0–12、秒数、画幅与配色 | 在宿主创建的 RenderTexture 上生成节目图案，供 Stage Screen 显示 |

**Stage Displays**　Package Manager 的 Samples 提供 LED、Tubes、CRT、Clean、Marquee Chase 和 Signal Arcs 六个材质。四个显示材质初始无节目，未配画源时为黑色。程序图案要由宿主更新秒数并绘制到纹理。[预设 API](../Runtime/HoStagePresets.cs)

## 舞台信号怎么接

- **一台节目机位，多块屏幕**　`ProgramCapture` 通过 CameraCaptureBridge 获取机位颜色。可由一块屏幕订阅，其余屏幕用 Texture 引用 OutputTexture。[HoLive 的共享工厂](https://github.com/HollowAmeChan/HoShader/blob/main/HoLive/Runtime/Output/HoLiveProgramFeed.cs)可按源机位和尺寸共用捕获，最后一块屏幕释放后再回收资源。
- **不希望舞台屏递归入画**　CameraCopy 创建独立机位，显示面需放在专用层。与角色同层会一并剔除。CameraTarget 借用现成 RT，需在源机位与叠加机位排除屏幕层。
- **逐帧录制**　`SetTime` 只驱动组件的时钟与自有视频。复制机位可由 `RenderCameraNow` 手动提交，自建 VideoClip 播放器需等待 `VideoFrameReady`。节目回授的进度随源机位渲染次数变化。
- **灯具与地台**　[HoLive 灯具](https://github.com/HollowAmeChan/HoShader/blob/main/HoLive/Runtime/Fixtures/HoFixture.cs)可用 `HoLensCells` 和 `PaintLens` 控制灯珠。发光材质不会创建场景光源。地台、桁架与镜面见 [Environment URP](https://github.com/HollowAmeChan/HoShader/blob/main/Environment_URP/Documentation~/index.md)。

## Layered Toon 的渲染条件

不透明、镂空模式提供本体 MotionVectors，镂空复用当前图层覆盖。透明、预乘、相加和 Custom 不写物体运动。材质 UV 与颜色动画不会产生对应的几何速度。

标准 URP 使用本体与描边、投影和深度通道。Ho 扩展可读取几何、身份、材质与语义。语义写入要求显示本体并写深度，由登记部件的标签筛选，权重 `_HoSemanticWeight` 默认 1，启用 `_HoSemanticMaskOn` 后再乘 UV0 上的 `_HoSemanticWeightTex.r`。Layered Toon 不含 Ho OIT Pass。

[编辑器状态同步](../Editor/EffectMaterialUtility.cs) · [验证入口](https://github.com/HollowAmeChan/HoShader/blob/main/Effect_URP/Tests~/README.md)

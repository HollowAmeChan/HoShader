# Stage Marquee 与 Stage Signal · 灯带和程序画面

[Effect URP](index.md) · [舞台屏幕](StageScreen.md) · [材质预设](../Runtime/HoStagePresets.cs) · [HoLive 灯具控制](https://github.com/HollowAmeChan/HoShader/blob/main/HoLive/Runtime/Fixtures/HoFixture.cs)

适用 Unity 6000.3，URP / HoURP 17.3。两个着色器都在 `Ho/Effect/URP` 下。它们只处理发光几何体和画面信号。需要照亮演员时，另布真实 Light。需要看见光柱时，在对应的灯上添加 HoVolumeLightSource 并在相机能看到的范围内设置大气介质。

## Stage Marquee

在网格上绘制灯带、灯泡、跑马灯、应援棒或剪影。使用不透明、自发光材质，支持 Forward、DepthOnly 和 DepthNormalsOnly。Package Manager 的 **Stage Displays** 样例内含 `Marquee Chase` 和 `Signal Arcs` 两个材质。前者使用 Unity 时间，后者需由宿主更新秒数并绘制到纹理。

| 属性 | 建议 |
|---|---|
| `_BaseColor`、`_Intensity` | 灯芯颜色和增益。HDR 亮灯超出 1 的部分可以进入 Ho 高级后处理里的 Glow。调光时先看无辉光的物体本身，再决定需要多少散射。 |
| `_ExternalTime`、`_Seconds`、`_Tempo` | 外部时钟设为 1 时使用秒数，0 时使用 Unity 时间。时间与 BPM 的乘积除以 60 得到拍数。可重复定位，脚本无需按帧积分。 |
| `_Sweep`、`_Count`、`_Speed` | 追光占比、空间周期数、每拍移动的周期数。速度可以是负数。 |
| `_Pulse` | 逐拍明暗变化，与空间追逐独立。 |
| `_Swing` | 绕握柄在局部 XY 平面摆动的弧度。模型的 Bounds 应覆盖摆动范围。 |
| `_Falloff` | 依 UV0 从中心向边缘衰减。一个发光面要有一套完整的 0–1 坐标。 |
| `_OpticDetail` | 反光杯细节，0–1。0 保持原来的灯带外观。高值使灯珠的中心、杯壁和细反光环更容易分辨，缩小时自动减弱细纹。每个灯珠需要独立的 0–1 UV0。HoLive 库存灯具使用 0.87。 |
| `_EdgeColor`、`_RimPower`、`_TopLight` | 控制视角边缘光、衰减与顶部偏向。剪影实测可从底色 #060711、Rim Power 5.4、Top Bias 1 开始。 |

同一个灯泡的所有顶点在 UV1.x 填相同相位，沿灯排从 0 增至 1。没有 UV1 时相位为 0，整排一起明灭。应援棒底端 UV1.y 填 0，顶端填距握点的局部长度。Unity 对应的是 `Mesh.SetUVs(1, ...)`，要避免导入或烘焙工具重新生成此通道。普通静态灯条保持 Swing 为 0。

用 `HoShader.EffectURP` 中的预设设置初始颜色与速度。下面的配置让追光每四拍走一个周期。为每个回路准备独立的属性块，统一维护时间和强度。

```csharp
// lamp 是单独的 Stage Marquee 材质，seconds 来自演出时钟。
HoStagePresets.ApplyMarquee(lamp, new Color(1f, .69f, .18f), gain: 2f, bpm: 120f);
lamp.SetFloat("_ExternalTime", 1f);
lamp.SetFloat("_Seconds", (float)seconds);
```

### 单个网格内的灯珠

灯珠网格可以给每颗灯珠的所有顶点写入相同的 `UV1.x = 从零开始的编号 / 总数`。通过 `MaterialPropertyBlock` 设置 `_CellMap`，四个分量依次为灯珠数量、亮灯位图的低 24 位、副色位图的低 24 位和混合量。最低位选第 0 颗。第 25 到 32 颗的亮灯位和副色位分别写在 `_CellMapHigh.x` 和 `.y`，范围为 0 到 255，最多 24 颗时可省略。这样浮点转换不会丢失低位。未点亮的灯珠也关闭自身发光边缘。亮灯位内的副色灯珠使用 `_CellColor`，其他灯珠使用 `_BaseColor`。数量或混合量为零时沿用整面效果。

```csharp
var block = new MaterialPropertyBlock();
lens.GetPropertyBlock(block);
// 12 颗中，每四颗亮三颗，中间那颗金色。
block.SetVector("_CellMap", new Vector4(12, 0x777, 0x222, 1));
block.SetColor("_CellColor", new Color(1f,.55f,.07f));
lens.SetPropertyBlock(block);
```

5 × 5 灯板只点亮首尾两颗、让末颗用副色时，把 `_CellMap` 设为 `(25, 1, 0, 1)`，`_CellMapHigh` 设为 `(1, 1, 0, 0)`。更换图案时一并写入高位，防止沿用上一帧的值。

编号在顶点阶段读取。每颗灯珠应有自己的一组顶点，避免在相邻灯珠间插值。此功能只控制灯面自发光，不会额外创建 Unity Light。HoLive 的 `HoLensCells` 与 `HoFixture.PaintLens` 可生成同一格式。

## Stage Signal

用 Graphics.Blit 将动态内容绘到线性 HDR RenderTexture，再作为 [Stage Screen](StageScreen.md) 的画面。将 `_Aspect` 设为显示面的展开宽高比。显示面的 LED、灯管和 CRT 采用独立材质参数，因此换成视频源时可以保留相同面板效果。

| 编号 | 画面 | 编号 | 画面 |
|---|---|---|---|
| 0 | 暗底 | 7 | 纯青色 |
| 1 | 白底双弧与星 | 8 | 青底金色纸片 |
| 2 | 细线与低位光晕 | 9 | 暗底散片 |
| 3 | 亮白 | 10 | 黑白灰格阵 |
| 4 | 滑动拼图与星光 | 11 | 青白格阵 |
| 5 | 旋转弧瓣 | 12 | 倒金三角与星 |
| 6 | 放射辐条 | | |

`_Ink`、`_Blue`、`_Cyan`、`_Gold` 为基础色。调节 `_Softness` 可改变片状图形的散焦。格阵的格线位置保持固定，变化发生在每格内部。亮白图案持续时间由外部演出表决定，输出前留意频闪。

```csharp
// signal 是运行时材质实例，rt 是自行分配的线性 RenderTexture。
var old = RenderTexture.active;
try
{
    HoStagePresets.ApplySignal(signal, pattern: 8, aspect: 5f);
    signal.SetFloat("_Seconds", frame / 30f);
    Graphics.Blit(Texture2D.whiteTexture, rt, signal, 0);
}
finally { RenderTexture.active = old; }
```

5∶1 主屏可用 1920 × 384 的半精度 RT。同一画面的 16∶9 侧屏可共用一张 960 × 540 的 RT。由宿主创建并销毁自己的材质实例和 RT，避免在编辑器中逐帧改写共享材质。

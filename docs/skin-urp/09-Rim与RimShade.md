# Rim 与 RimShade 基础版本

日期：2026-10-04。目标 Unity 6000.3 / 标准 URP 17.3.0。

按用户决定，厚度只预留输入接口，先用边缘光和暗边完成可调的基础效果。两个组分各自使用 `shader_feature_local_fragment`，可单独关闭，不需要 lilblock、HoURP 或专用 Renderer Feature。

## 参考与职责

本地参考 `jp.lilxyzw.liltoon-2.3.4/Shader/Includes/lil_common_frag.hlsl` 的 `lilRim`、`lilRimShade` 及属性默认值：视角边缘、法线混合、方向分离、独立背光色和乘法暗边。按这些控制的含义重新实现，不引入 lilToon 模板体系，也不分发 Poiyomi Pro 代码或资源。

Rim 加在 diffuse 与 specular 合成之后。RimShade 乘到直接/间接 diffuse，再叠加高光和 Rim，因此不会压暗油脂高光或已经合成的边缘光。当前不是物理扩散或厚度透射模型。

## 算法

视角量 `edge = pow(saturate(1 - abs(N·V)), power)`，法线在几何与基础法线之间插值后归一化。边缘范围与柔化通过平滑阈值控制，屏幕导数给出最小宽度，零柔化也避免重合阈值。Rim 的导数在进入灯循环前计算。

Rim 对每盏像素灯取半兰伯特方向量，分别选择受光侧与背光侧，后者默认强度零。方向范围分母限制到 0.01；方向影响为零时不计算背光。灯色、距离、可选阴影控制真正的受光部分。可显式加入不受灯的视角分量，该分量只计算一次。遵循 URP 光照层筛选和 Forward+ 额外方向光循环；顶点附加灯不计算方向 Rim。

RimShade 使用视角边缘、R 遮罩、强度与颜色 Alpha 得到权重，颜色 RGB 限制在 0..1 后乘 diffuse。Rim 使用 HDR 色与 Alpha；RimShade 为普通色。两张遮罩使用基础 UV、R 通道和线性导入，缺图白色。

厚度接口无效时影响为中性。有效艺术薄度与 Rim 的权重正相关、与 RimShade 的权重负相关，影响默认零；这是可选美术权重，未消费米值，也未添加额外采样。

## 代码和界面

- `skin_urp_rim.hlsl`：两个关键词各自保护实现，共用边缘带函数。
- `skin_urp_lighting.hlsl`：Rim 按灯累加、RimShade 在 diffuse 合成处相乘。
- `skin_urp_input.hlsl`：固定 UnityPerMaterial，变体开关不改变布局。
- `SkinUrpShaderGUI`：“边缘效果”内两个独立开关，常用遮罩/强度、色、范围、柔化；其他控制折叠。
- `SkinDebugView`：Rim 与 RimShadeMask，关闭的组分返回零。
- `SkinLutDemoScene`：菜单生成 Off / Rim / RimShade / Both 四个自有材质球。

## 验证

本地独立工程 `_Release/_UnityTest/SkinURPValidation`，Unity 6000.3.15f1 / URP 17.3.0，不添加 Ho Renderer Feature。

三条路径 Forward、Forward+、Deferred 的真实浮点 GPU 读回均通过：独立关键词及四种组合、关闭变体时零贡献、遮罩零值、无厚度来源的中性行为、暗边不改变高光、暗边与 Rim 合成顺序、附加方向光、无灯/显式不受光、接收阴影与覆盖、方向侧/背光色、零柔化和 -0.99 方向范围。

同时回归两层 LUT 的材质资源归属、复制、Undo/Redo、重导入、自定义空色表、AO/原生阴影、多灯与双瓣高光/探针。包解析、面板绑定及固定 CBUFFER 契约通过：47 个非纹理属性在常量缓冲内，9 个纹理属性在其外。

Windows x64 开发构建与 D3D11 播放器检查通过。场景实际引用四种材质，播放器逐个验证 Rim 与 RimShadeMask 的零/非零输出，确认四种变体没有被错误剥离；全屏浮点读回不含 NaN/Inf。对照图保存在本地 `TestResults/SkinLut/Player/player-comparison.png`，从左到右为 Off、Rim、RimShade、Both；材质球只用于职责对照。

本地检查入口：`SkinLutValidation.Run`、`SkinLutBuildValidation.Run` 和播放器参数 `--skin-lut-check`。检查源保存在该独立工程的 `Assets/Editor` 与 `Assets/SkinLutPlayerCheck.cs`。结果日志位于仓库 `_Release/skin-lut-{validation,build,player}.log`。

切换未编译变体后直接在同一 Editor tick 请求离屏读回，初次出现 NaN 或旧变体输出；稳定读回及各分项均正常。检查源改为在请求前 `ShaderUtil.CompilePass(material, 0, true)` 同步编译，首次读回也通过。生产 Shader 不增加 NaN 掩盖逻辑。导入工作线程的子资源异常则通过禁止在 worker 创建子资源修复。

人物外观、移动/XR、GPU 成本和有效厚度 provider 的实际输入仍未验收。

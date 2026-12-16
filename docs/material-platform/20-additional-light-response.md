# 附加光强度、颜色和峰值限制

本功能用于同一组舞台光源照到不同材质时，分别控制皮肤、眼睛、发丝、服装和特效的响应。保留原有 URP 光照循环、Ho 阴影接收、光层和材质属性 ID，无需重建旧材质。渲染管线仍决定哪些灯进入照明计算。

## 控制顺序

1. **颜色**由 `_AdditionalLightSaturation` 控制。1 保持原灯色，0 取灯色与 `(0.2126, 0.7152, 0.0722)` 的点积作为灰度，中间值线性插值。逐像素路径在灯光采样后、与材质颜色相乘前处理。顶点合并路径按合并结果处理。在线性工作空间，这组系数保留入射光的相对亮度。材质纹理和阴影仍能改变最终像素的颜色与亮度。
2. **高光**由 `_AdditionalLightSpecular` 在各材质现有模型内调整。0 关闭附加直接高光，1 保留原增益，范围 0 到 2。仍受材质自身高光开关和遮罩控制。发丝为了兼容旧材质，附加高光默认关闭。
3. **强度**系数缩放附加光贡献，包括新增的附加高光。原有的 Cloth、Hair 及 Layered Toon 强度属性和值继续生效。
4. **峰值**由 `_AdditionalLightLimit` 控制。0 或负值关闭。正值时，若附加光总贡献三个通道中的最大值超过该值，RGB 同乘「限值 ÷ 最大值」。多盏灯共用这个上限，保持合成后的色相。该值是着色器工作空间中的附加光通道值，曝光、雾效和后处理仍能改变输出亮度。主光、GI、环境反射和自发光独立。

| URP 材质 | 强度属性 | 附加高光默认值及作用范围 |
| --- | --- | --- |
| Skin / Stylized | `_AdditionalLightStrength` | 1，皮肤直接高光 |
| Skin / Eye | `_AdditionalLightStrength` | 1，眼部直接高光 |
| Hair | `_AdditionalLightStrength` | 0，逐像素模式可以复用主、次瓣和 PBR 纹理 |
| Cloth | `_AdditionalLightIntensity` | 1，GGX 和丝绸瓣 |
| Fuzz | `_AdditionalLightStrength` | 1，基础和纤维高光。Sheen 与透射仍由原开关控制 |
| Effect / Layered Toon | `_AdditionalLightStrength` | 无独立直接高光，按原有照明混合权重处理 |

优先使用逐像素附加光。只有原来会分别求灯光方向和高光的路径才支持逐灯高光。Skin 和 Eye 使用顶点漫反射合并时无法恢复逐灯高光。Hair、Cloth 和 Fuzz 顶点路径也保留漫反射边界。Layered Toon 的描边仍按原有 `_OutlineLighting` 处理顶点合并光。

## 调整示例

对单独的角色材质实例调用以下函数。先保留主光检查五官，再依次增加附加灯的亮度、颜色和高光。面部可以从低饱和开始，服装和发丝可保留较强灯色。示例值仅用于排查与调光，项目不自动写入任何角色资产。

```csharp
static void TuneFill(UnityEngine.Material instance, float strength, float saturation, float peak, float specular)
{
    if (!instance || !instance.HasProperty("_AdditionalLightSaturation")) return;
    string gain = instance.HasProperty("_AdditionalLightIntensity")
        ? "_AdditionalLightIntensity" : "_AdditionalLightStrength";
    instance.SetFloat(gain, strength);
    instance.SetFloat("_AdditionalLightSaturation", saturation);
    instance.SetFloat("_AdditionalLightLimit", peak);
    if (instance.HasProperty("_AdditionalLightSpecular"))
        instance.SetFloat("_AdditionalLightSpecular", specular);
}
```

共享计算位于 [HoAdditionalLightResponse.hlsl](../../ShaderLibrary~/Lighting/HoAdditionalLightResponse.hlsl)。修改权威文件后运行 `python Tools~/ShaderLibrary/sync.py --write` 并检查镜像差异。见[独立 GPU 色卡与旧版对照](../../Tests~/Stage/README.md)。

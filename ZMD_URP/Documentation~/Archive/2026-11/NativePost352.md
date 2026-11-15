# 原352 Bloom/暗角消费者的GPU对照

2026-11-15。包内 `Hidden/HoShader/Endfield/NativePost` 新增pass1 `EncodedOutput352BloomVignette`，对应原UberPost native352、`BLOOM,VIGNETTE`。原304的pass/core前缀保留；304历史证据不改写。此检查仅验证后期合成消费者，不作为游戏整帧或Bloom生成链验收。

## 资源与算术合同

- t0为scene-linear HDR，t1为预先生成的Bloom，t2为1024×32线性FP16原LUT候选；测试显式使用LinearClamp、LOD0。
- 新增 `_BloomTexture`、`_NativePostBloomParams`、`_NativePostBloomThreshold`、`_NativePostBloomTint`。保留原阈值/底色重构、压缩分支、bitcast常量与mad顺序。
- 输出为non-sRGB RGBAFloat内已编码sRGB值及原dither；禁止再次gamma编码。
- Bloom强度非零时，黑色Bloom输入并不等于原304，因此不能将304显示结果当作实际352结果。
- 原352 PS SHA256 `AB47BE6896022308B646557F6AC329DD1D6AB9750E3DDDE0A4497091EC6B7F49`；VS `A8C084C37EBA0ECC78F26D984A2B8C658F8D743002048C84431807D9DEE0CE4E`。原字节只在本机解包目录，未随包分发。

## 已完成的对照

`EndfieldNativePost352Checks.Run` 在Unity6000.3.15f1、Linear、D3D11、RTX4060后台运行。六个case全部PASS，共5,627,904个RGBA分量，最大误差及alpha误差均为0。独立Python随后重新核验保存的raw文件与原DXBC expected：六组逐字节相等，没有推断或调整行方向。

| 输入组 | 范围 |
|---|---|
| 4组96×64受控非对称图像 | 阈值两侧、零/非零Bloom、压缩分支、z=0/.65/1、非灰tint、alpha越界、split及四种flip |
| 2组960×720当前场景HDR | 同一实际4:3场景输入，显式合成的非零Bloom，两份独立原LUT候选 |

输出目录相对 `Tests~/ZMD_URP/`：

| 证据 | SHA256 |
|---|---|
| `UnityProject/TestResults/NativePost352-20261115-061858/native-post352-checks.json` | `4C6F76BE5C1DA9C7B0C4E50467AE1F32991E5588F33F379478999E788F73E528` |
| `Research/NativePost352_20261115/fixtures-v2/consumer-fixtures.json` | `42DAEF7AD574746E2F171989C8393E8B55238523FB6EA93926A307A8959115A7` |
| `Research/NativePost352_20261115/independent-unity-verification.json` | `20029C9082437DD32A9354F624708C583AC71C6E0D74C62DA1B40F85B46B2DF0` |
| `Research/NativePost352_20261115/runner-provenance.json` | `C141DB4E9874B7E966CD666D4B7A0BCCA2D7E7C8FB5E86291247486051049052` |

v1保留因旧runner binary没有显式sampler报告而未完成的历史。v2将原Program.cs/csproj原样复制到隔离研究目录构建runner，钉住EXE和DLL两者及实际sampler描述；没有覆盖旧runner或304证据。

## 仍需完成

六组的Bloom输入都是明确的受控纹理，其中场景组也是合成Bloom。原Bloom prefilter/downsample/upsample的Unity数值对照、捕获尺寸链调度和实时集成需另行验证。捕获仍缺HDR/Bloom/LUT/最终RT像素，实际LUT环境winner未知；GUI呈现、DoF、相机与舞台、原游戏同帧差异也不由此关闭。参见 [LivePostBindings.md](LivePostBindings.md) 与 [LiveNativeDisplay.md](LiveNativeDisplay.md)。

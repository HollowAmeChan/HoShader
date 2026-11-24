# 10 法线驱动织纹：干净人字纹与斜纹母版

日期：2026-11-24。本组继续 [07](07-EndministratorWovenNormal.md) 的女管理员 Cloth01 E1/E2。目标是把细织纹的结构与褶皱、设计线、BC5 残差分开，做可以画图和平铺的干净私有几何母版。**这些高度是理想几何，不是从游戏恢复的原始实测高度**。所有图片和详细来源报告留在仓库根部被 Git 忽略的 `Tests~/HoZmdTextureResearch/PrivateDerivatives/NormalWeaveStudies-20261124`，不进入 UPM 图片资产或公开样例。

## 来源核验和频率

生成器直接调用现有 [analyze_reference_crops.py](../Tools~/analyze_reference_crops.py) 的 `analyze_sample`，重新核验两组 D/N/P 的绑定报告、原 native Texture2D、payload、manifest、PNG 和裁片，逐像素比较裁片与原 PNG 的精确矩形。共核验 17 个来源文件；运行前后另重算全部选区文件及这些来源文件的 SHA256，输入未改变。完整 mesh/material/renderer 绑定证据仍见 [07](07-EndministratorWovenNormal.md)。

| 样本 | UV0，左下原点 | PNG 像素矩形，右/下不包含 | Normal 裁片 SHA256 |
|---|---|---|---|
| E1 | `[0.640625,0.609375,0.765625,0.734375]` | `[1312,544,1568,800]` | `d67f9d131c9bd0428e1ddcc217bad1216ea11585bf3495bbef9ab3164bdb9ab4` |
| E2 | `[0.84375,0.71875,0.96875,0.84375]` | `[1728,320,1984,576]` | `03b19a89db9a2c048d0fe965fabfde78e0886f9b6a83a4e94312648cf9af6fc0` |

两张来自 `20261016_66da2b09/T_actor_endminf_cloth_01_N`，2048²、线性 BC5；源 PNG SHA256 是 `452d9d2e46484e52b3791e45e7bd4e9fdf177ac4c272d198de11624655790559`。B=0 是 BC5 解码预览的填充值，不是原作者把 Z 法线写为零。

在原值 RG 上先以 float64、reflect 边界的 Gaussian sigma=8 分离宽尺度项，再对细节项作二维 Hann DTFT 子频点拟合。这里只为测量和查看分频；**滤波后的像素不进入母版**。坐标是 PNG X 向右、Y 向下，频率单位为 cycles/source-pixel。

| 相干峰 | E1 `(fx,fy)` | E2 `(fx,fy)` | 结构读法 |
|---|---|---|---|
| 轴向主载波 | `(0.2054808,0.0000016)` | `(0.2054980,0.0000030)` | 脊线近竖向，间距约 4.866 px |
| 半横频/纵向载波 | `(0.1027530,0.2054788)` | `(0.1027451,0.2054794)` | 横向还有约 9.733 px 的较完整重复 |
| 负向对角载波 | `(0.2054780,-0.2054880)` | `(0.2054928,-0.2054869)` | 脊线方向约 45° |

报告还保留正向对角、半横频轴向及另一手性半横频峰，避免只取一条斜线误读成单向纹。左右分支的源幅度不相同；干净模型有意统一分支。两裁片平均给出的矩形几何参考单元为 **9.732861 × 4.866674 source pixels，约 2:1**。它是解释相干峰的一个方便单元，不证明是唯一纺织组织基本单元。

把每张裁片分成四个 128² 子区，再独立拟合轴向主载波，E1 的局部频率范围约为 `(3.82e-5,2.49e-5)`，E2 为 `(2.30e-5,3.59e-5)` cycles/pixel。两处选择区的织纹周期很稳定，亮暗和倾斜法线的宽尺度变化没有改变这个重复结构。归一化、去均值、Hann 后的 RG 谱中，半径频率 ≥0.04 的能量占 E1 92.96%、E2 96.05%；E2 的局部 V 形设计元素仍在源图中，不能因此把它当作已清理的通用纹理。

上述小数是优化器结果，不是置信区间。256px Hann 主瓣的近似半宽是 `2/256=0.0078125` cycles/pixel；128px 局部窗口为 0.015625。局部频率范围描述这两个有限样本的漂移，不能当作恢复精度。每轴 Nyquist 是 0.5，源主载波每周期只有约 4.87 个采样；每轴任一频率 >0.4 的能量仍有 E1 12.05%、E2 12.62%。高次谐波可能混叠，纱线截面、尖角宽度、纤维、物理毫米尺度均无法从这些像素唯一推出。512² 母版的精细采样是几何重绘，不是找回了源中不存在的细节。

## 为什么不声称恢复了原高度

假定正 Z 切线法线，令 `nxy=RG*2-1`、`nz=sqrt(1-dot(nxy,nxy))`。PNG 的 +Y 向下而切线 +Y 向上，因此在等物理尺寸 texel 的平面假设下，高度坡度应为 `hx=-nx/nz`、`h_imageY=+ny/nz`。标量高度的坡度必须满足混合偏导一致，亦即无旋。

本研究对坡度作 sigma=8 宽尺度扣除及 Hann 窗，在径向频率 ≥0.04、同时 `abs(fx),abs(fy)<0.45` 的频带作 Helmholtz 梯度/旋转分量分解；另检查去掉 16px 边界的中心差分 curl。

| 样本 | 约定 +G：梯度分量能量 | +G：非梯度分量能量 | 若翻转 G：非梯度分量 |
|---|---:|---:|---:|
| E1 | 90.97% | 9.03% | 21.48% |
| E2 | 91.09% | 8.91% | 21.31% |

正确处理图像 Y 方向后的一致性更高，但源样本并非在这个简单模型下可被精确积分的纯坡度。BC5 量化、有限窗口泄漏、重采样、法线混合以及未知 UV 到切线的局部尺度/度量都会造成残差；**这不是断言未压缩原作者法线一定没有高度来源**。本工具没有对源法线作 Poisson 高度恢复，更没有把积分结果包装成测量高度。源 normal 的形态和相干周期只指导新几何。

## 两种干净母版

生成器为 [make_clean_twill_studies.py](../Tools~/make_clean_twill_studies.py)。人字纹用 128×64 的一个单元，4×8 次复用成 512²；单向斜纹用 128² 单元，4×4 次复用。每格来自同一份整数像素，完全无随机项、每格漂移、压缩残差、衣褶包络、宏观设计线或窗口拼接。两种都从规则高度场导出法线。

人字纹先用有限解析三角级数 `T(u)=8/pi² * sum(cos(2*pi*n*u)/n²), n=1,3,5` 定义圆润的 V 形相位，再以

`H=0.18*cos(4*pi*u)+0.82*exp(3*(cos(2*pi*(v-0.5*T(u)))-1))`

绘制细脊与弱轴向支撑。左右方向严格重复，V 尖采用光滑级数圆角，未用硬窗口交叉混合。系数与三个奇谐波是明确的干净造型选择，既不复制源残差，也不声称原纱线截面就是这个形状。

单向斜纹使用

`H=0.90*exp(2*(cos(2*pi*(u-v))-1))+0.07*cos(8*pi*u)+0.03*cos(8*pi*v)`

提供连续对角脊和较弱的经纬载波，便于比较手性。它是旁支几何实验，不是已从这两块法线证明的 2/2 织物组织；不据此给整个衣服分类。

每种目录包含：

- `CleanHeight16.png`：线性灰度 uint16 相对高度，0…65535；无原始高度或物理单位标定。
- `NeutralMask8.png`：黑低白高的线性中性画图引导，不是测得的底色、roughness、AO 或透明度。
- `NormalRGB8_Subtle/Standard/Strong.png`：常规正 Z 切线法线，三个总坡度 RMS 分别为 0.16、0.35、0.60。
- `Repeat3x3_Mask.png`、`Repeat3x3_Normal.png`：对完整 512² 母版再作 3×3 平铺。
- `GeometryInspection.png`：相同比例的灰度/法线/固定斜光检查，便于看几何是否仍有大形变化或噪点。
- `study.json`：公式、来源周期、单元大小、导数尺度、法线一致性和逐项周期指标。

高度先量化并写成 16bit，再对这个实际导出的高度单元取周期谱导数；偶数尺寸的 Nyquist 导数置零。切线法线是 `normalize(-hx,+h_imageY,1)`，强度改坡度而不是缩放已编码 RGB。RGB8 直接存 `n*.5+.5`，不是 BC5 的 B=0，也不是 Unity 的 AG 打包。当前研究 Shader 直接读 RG 时，应按 Default、sRGB=false 的线性数据读入；`RGBNormalRenderInputs.json` 提供六张法线的路径和 SHA，用于根代理可选的 Unity 功能测试。

## 验证与视觉检查

运行现有来源核验后，生成器验证：16bit PNG 逐像素往返一致；所有单元整数最大误差为 0；对齐单元均值范围为 0；单元频谱格点外能量为 0。周期性的意义是一个函数跨边界连续采样，不是要求相邻两端 texel 值相同；特别是法线的反向坡度不能靠复制边缘去“修缝”。报告同时记录 wrap 一步与普通一步的 RMS，未修改边缘像素。

六张 float 法线的长度误差约机器精度，导数混合偏差 RMS 为约 `1e-16`；RGB8 角度误差最大值低于 0.5°，RG 均未越出单位圆。量化 RGB 会引入有限误差，所以报告另外给出按 RG 重建 Z 后的坡度相对 RMS 误差，而不把 uint8 normal 冒称为精确无旋场。生成器对一致性和周期性实行数值门槛，并用 `--verify` 再生成全部 **22 个文件**，逐字节比较通过。

已实际查看原 E1 通道图、源 64px 放大、宏观/微观分频图、最终同 XY 比例的源/母版对照和人字纹固定斜光图。最终母版没有颗粒和格间包络；人字纹为规则 V 脊，斜纹为规则单向对角脊。清理有意增强了结构可读性；两者不是原衣服的一比一渲染复刻。图上的 source/view-only 分频证据仍含原像素，不能当成可发布母版。

测量与母版生成在 Unity 外执行，固定斜光是 NumPy 几何检查。随后本轮独立宿主按 RGBNormalRenderInputs.json 校验六张法线的 SHA/尺寸，在固定底色、无 Silk/Coat 的材质上分别运行近/远法线 A/B，共12项通过；它们纳入 [Surface Palette 的36项检查](11-SurfacePaletteAndControls.md)。这覆盖所测材质和视距的静态响应，未做连续相机运动或全平台验收。

本机结果：

- [源/干净母版对照](../../Tests~/HoZmdTextureResearch/PrivateDerivatives/NormalWeaveStudies-20261124/Inspect_SourceVsClean_VIEWONLY.png)
- [宽尺度与微法线分离](../../Tests~/HoZmdTextureResearch/PrivateDerivatives/NormalWeaveStudies-20261124/Inspect_SourceScaleSeparation_VIEWONLY.png)
- [人字纹检查](../../Tests~/HoZmdTextureResearch/PrivateDerivatives/NormalWeaveStudies-20261124/Herringbone/GeometryInspection.png)
- [完整报告](../../Tests~/HoZmdTextureResearch/PrivateDerivatives/NormalWeaveStudies-20261124/normal-weave-report.json)

从仓库根目录复现，或用 `--output` 写入同一私有父目录下的新研究路径：

~~~powershell
python HoZmdTextureResearch/Tools~/make_clean_twill_studies.py
python HoZmdTextureResearch/Tools~/make_clean_twill_studies.py --verify
~~~

报告保留工具 SHA、NumPy/Pillow/SciPy 版本、source build、UV/像素矩形、native/payload/PNG/裁片 SHA、实际 renderer 关联及各输出 SHA。相同版本环境下可逐字节复现；跨库版本的 PNG 压缩字节与优化器末位不保证相同。

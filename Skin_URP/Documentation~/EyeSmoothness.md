# Eye · 光滑度与反射

[Skin 和 Eye](index.md) · [采样实现](../Runtime/Shaders/EyeInput.hlsl) · [缓冲写入](../Runtime/Shaders/EyeHoBuffers.hlsl)

| 输入 | 计算 | 坐标 |
| --- | --- | --- |
| `_SmoothnessMap` 已绑定 | `saturate(R × _SmoothnessMapScale)`，倍率默认 1 | 原始 UV0，贴图独立 ST 和采样器 |
| 无图 | `saturate(_Smoothness)`，Eye 默认 0.65，Skin 默认 0.42 | 无 |

两套数值独立保存。绑定贴图后标量不再参与，解绑可恢复。脚本增删贴图后调用 [`EyeMaterialUtility.SyncMaterial`](../Editor/EyeMaterialUtility.cs) 派生 `_UseSmoothnessMap`。该标志不增加贴图关键字。

**着色与捕获**　Eye 的 Forward、角色捕获和几何材质写入共用 `EyeSmoothness`。材质 R 表示感知粗糙度 `1 − smoothness`，金属度 0，F0 为 0.04。覆盖图、发光和表面模式独立。

**Ho RT**　支持 Eye 的材质适配器将图和 ST 映射至 `_SmoothnessTex`，倍率映射至 `_HoRTSmoothnessMapScale`，指派标志选择对应的独立 R 路径。无图时使用标量。对照光栅和 RT 时检查采样器、ST、倍率与指派标志。

**迁移**　若此前按主色 ST 再叠加光滑度 ST，则 `scale = mainScale × mapScale`，`offset = mainOffset × mapScale + mapOffset`。此前的强度系数应写进贴图倍率，包括 0。源通道在 A 时需保留实际数值并转入 R。已有资产先核对原解码方式，避免重复进行 sRGB 转换。

[材质回读测试](https://github.com/HollowAmeChan/HoShader/blob/main/Skin_URP/Tests~/README.md) 可对照 `EyeSmoothnessChecks.Run` 的独立 ST、倍率为 0、解绑回退和各表面模式。

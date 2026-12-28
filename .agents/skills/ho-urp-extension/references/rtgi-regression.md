# RTGI 跨进程回归

适用于重开后亮度漂移、部分纹理随机变灰、时域闪点或修改了光追材质和生命周期的情况。按[隔离验证](../../../../docs/HoUrpExtension/Validation.md)准备副本。普通校光无需导出全部 GPU 缓冲。

## 先判断样本能否比较

1. 记下实际解析的包版本与提交、Unity、GPU、图形 API、质量档、相机 Renderer 和混合后的 Volume。分开记录显式启用与继承默认值的机位。核实网格、子网格和材质数量，检查导入器、缺失脚本与贴图。缺模型的空画面可能非常稳定。
2. 从 Base 相机实际消费的混合层跟到 [RTGI 产品](../../../../HoUrpExtension/Documentation~/Renderer.md#按相机和混合层决定是否计算)。确认该视图确有产品、帧号前进、尺寸正确、有效表面和光线命中非空。记录排除原因。无 DXR、测试跳过、未请求或回读失败都要单列。
3. 同一版本至少做两次独立启动，修前和修后各自成对。另列版本间差异与外部参考。先各测一次空 Library 首开和暖启动，定位只在导入或进入播放时出现的错误。比较同类启动时固定其他条件。
4. 对齐镜头、视图与非抖动投影、动画姿态、光源、输出规格、切镜及重置序列。按这台相机实际完成的绘制次数取样。TAA 另核对 `frameCount + jitterFrameCountOffset` 的有效采样相位。灯表比较有效数量及对应记录，忽略容量尾部。保留短时间连续播放与固定时刻两种对照。
5. 记录有效像素、原始 GI、降噪输出和最终图。线性浮点 RGB 与 8 位 PNG 分开报均差。PNG 一样时仍可能存在很小的 GI 漂移。原始 GI 一致但降噪或成片不同，继续查相应历史、时间步和后处理。逐项停用时域、空域或降噪仅用于定位，验收恢复原配置。

## 在首次分歧处分流

| 观测 | 下一步 |
| --- | --- |
| 主表面深度、法线或材质不同 | 先看差异位置。逐个隐藏可疑装饰、合并网格和子件，再一起隐藏。查骨骼姿态、重叠面、队列和材质同步。记录诊断遮罩，原样再测一次。 |
| 有效主表面相同，次级命中几何不同 | 核对光线、随机序列、切镜、RTAS 实例、LOD、剔除与裁切。位置或几何法线不同的样本不能用来判断贴图绑定。 |
| 相同次级几何上，底色或镜面参数变化 | 固定光线，用已知线性常量纹理分别标记主贴图和金属通道。只改变同一加速结构中另一种不透明遮挡材质是否存在，重建后复测。只统计重新命中同一实例的光线，报告失配数。 |
| 同一批可比命中材质相同 | 分查着色法线、自发光、采样权重、有效灯表、可见性和复用历史。跨场景重复后再归因，保持场内曝光和灯光不变。 |

混用不同材质布局时，检查[只遮挡路径](../../../../HoUrpExtension/Documentation~/Renderer.md#rtgi-次级命中与只遮挡材质)有无把外来属性复制进命中材质。保留裁切语义，验证未知不透明面能遮挡且不会使有纹理的邻面变灰。用 [RTGIMaterialHistoryTests](../../../../HoUrpExtension/Tests/Editor/Post/Scene/RTGIMaterialHistoryTests.cs) 查属性与适配器切换，再用 [MixedOpaqueMaterialsKeepTheAuthoredSecondaryTexture](../../../../HoUrpExtension/Tests/Editor/RayTracing/HoRayTracingTests.cs) 在 GPU 读回实际颜色。

## 有逐像素读回时

[compare_rtgi.py](../scripts/compare_rtgi.py) 只读两个文件前缀，依赖 Python 3 与 NumPy。两个前缀各需同帧的 `-history.bin` 和 `-secondary.bin`。可选 `--radiance gi` 读取 `-gi.f32`，也可按采集命名选择 `raw`、`filtered` 或 `denoised`。例中 GI 为 1280 × 720，换分辨率时传实际缓冲像素数。

```sh
python scripts/compare_rtgi.py runA/shot runB/shot --pixels 921600 --radiance gi
```

- 使用小端逐像素紧排数据。核对[主表面写入](../../../../HoUrpExtension/Runtime/RayTracing/Direct/Shaders/HoRTDIApplicationBridge.hlsl)的 20 字节、[次级命中](../../../../HoUrpExtension/ShaderLibrary/RTGI/HoRTGISecondaryData.hlsl)的 48 字节和可选 RGBAFloat 的 16 字节。结构变化、其他格式或自定义诊断标志需先适配。比较前自行核对宽高、投影和行序。
- 主表面差异按全帧计数。双方深度非零且 `flags == 1`，再要求世界位置与几何法线逐位相同，才进入 `matched_geometry`。`material_changed` 比较漫反射及镜面与粗糙度两个打包字。着色法线和自发光独立计数。几何相同仍可能有重合实例。
- 输出只有诊断值。没有可比命中时退出码为 3，格式错误为 2。检查命中覆盖率与有效光照，不能只看差异数。全帧 `rgb_mae` 取线性 RGB 的平均绝对差。

## 生命周期与证据

- 进入播放提示缓冲泄漏时，从分配栈定位持有者。区分 Renderer 销毁、GPU 工作完成、脚本重载与编辑器退出。按[延迟释放](../../../../HoUrpExtension/Documentation~/Renderer.md#编辑器重新加载脚本时的光追资源)验证已记录的栅栏和无栅栏两种路径，用同一测试文件里的 `HoRTRetirementTests` 检查重载后没有下一次更新也能正确回收。避免强制释放仍被 GPU 引用的资源。
- 分开记录读回成功、编辑器日志、进程退出码。进程异常退出保留 PID、退出栈与最后成功阶段，单独复跑。涉及 D3D12 管线缓存时可给每个子进程独立的 `TEMP` 与 `TMP`。保留共享缓存，不凭一次隔离成功推断驱动根因。
- 留下版本、配置、复现脚本、独立启动对照图、逐镜头指标和代表性失败样本。删除隔离副本或逐帧转储前，先在无转储条件下复查图表、热图及链接，标明哪些分析需要重新抓帧。

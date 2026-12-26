# 主线变化与升级核对

[手册](index.md) · [工程配套](integration.md) · [版本清单](https://github.com/HollowAmeChan/HoShader/releases)

以下增量以 [v20261220-121830](https://github.com/HollowAmeChan/HoShader/releases/tag/v20261220-121830) 为对照。包的语义版本可以保持不变。定位版本差异时同时记录 `version_info.json` 里的日期号和源提交。

## 可以直接使用的能力

| 模块 | 增量 | 升级时检查 |
| --- | --- | --- |
| [HoLive 器材](../HoLive/Documentation~/Fixtures.md) | 新增 Bank8、Marquee8、Halo12、FresnelDoor、Dome、Lantern、Petal7。现有 21 款灯型、42 个落地或吊装预制件，另有 15 件道具和 6 套组合 | 旧型号与槽位保留。已导入的样例是工程副本，先比对场馆引用和自定义编排 |
| [灯面与场景](../Effect_URP/Documentation~/StageLighting.md) | 镜片待机为中性白。Stage Marquee 的 `_OpticDetail` 增加灯珠反光杯细节，默认 0，库存灯具使用 0.87 | 旧材质保持原外观。每个灯珠需要独立 0–1 UV0。镜片颜色仍可被编排和现场覆盖 |
| [平面反射](../HoUrpExtension/Documentation~/Renderer.md#平面反射的镜中阴影) | 「镜中阴影」按探针选择全部、仅主灯、无阴影。默认全部 | 配套 [HoURP 单相机阴影请求](https://github.com/HollowAmeChan/HoUrp17.3.0/blob/main/Documentation~/shadows.md)。只改变该次离屏实时阴影，镜面数量仍受相机调度限制 |
| [体积光](../HoUrpExtension/Documentation~/Renderer.md#单独控制光束里的阴影) | 固定光源的遮挡可预先烘焙到稀疏区域 | 核对介质覆盖及静态收集条件。带 HoLive 脚本的层级不能参与。移动灯具保留实时路径 |
| [RTDI 与 RTGI](../HoUrpExtension/Documentation~/Renderer.md#光追直接光和间接光) | 两个 Renderer Feature 的「追踪范围」可分别启用「仅在混合或调试时计算」，默认关 | 直接读光照纹理或需要预热时先保留持续计算。打开后用「运行状态」核对本机位是否按需跳过 |

## 已有工程的回归重点

- **蒙皮与光追**　稳定网格减少重复顶点解码，几何槽位复用命中实例表，DI / GI 共享部分表面数据。检查静止到运动、换装、同帧多相机与切镜后的第一帧。
- **遮蔽与角色特写**　GTAO、角色模糊、SSS 与景深收窄计算范围。角色投影忽略无效投影物边界。对照片段应包括发梢轮廓、极近景、快速运动和无效投影物。
- **空气与舞台机位**　局部体积阴影和太阳积分减少冗余工作。舞台相机复制避开不适用的内置立体目标设置。分别检查灯面、真实照明、光束、[节目帧计数](../HoLive/Documentation~/Rendering.md)和不同机位的时域历史。
- **安装与归档**　光照及空间输入相关的运行时程序集已解除循环依赖。各包提供独立手册，开发方案与技能保留在源码仓库。确认安装的是同批 Effect、Environment、扩展和 HoLive。

性能收益取决于场景和硬件。做 GPU 对照时固定相机、分辨率、可见灯、层开关、采样和预热，分开记录首次建立资源与稳定帧。

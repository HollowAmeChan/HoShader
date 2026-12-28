# HoShader

**[下载发行包](https://github.com/HollowAmeChan/HoShader/releases/latest)** · [功能索引](Documentation~/index.md) · [材质选型](Documentation~/materials.md) · [跨包接入](Documentation~/integration.md) · [主线变化](Documentation~/changes.md)

HoShader 把 **角色材质、相机渲染和舞台演出** 接到同一套 Unity 工程里。角色网格可以把关节张力、皮肤薄度和刘海遮挡交给渲染器，分层后处理可以只命中指定角色的一件衣服。演出端按时间驱动灯组和观众，再将机位画面送回场内大屏。

<a href="Documentation~/integration.md">
  <picture>
    <source media="(max-width: 760px)" srcset="Documentation~/images/rendering-compact.svg">
    <img width="100%" src="Documentation~/images/rendering.svg" alt="从角色、场景和编排数据，到材质、HoLive、渲染扩展与节目画面">
  </picture>
</a>

## 主线变化

- **[舞台库存](HoLive/Documentation~/Fixtures.md)**　新增 7 款灯具，库存达到 21 款、42 个落地或吊装预制件。单灯和组合在待机时采用中性白镜片。
- **[光束与反射](HoUrpExtension/Documentation~/Renderer.md)**　固定背景灯可以烘焙稀疏可见性。单个平面反射探针可选择全部阴影、仅主光或关闭实时阴影。
- **[光追预算](HoUrpExtension/Documentation~/Renderer.md#光追直接光和间接光)**　RTDI、RTGI 可分别跟随相机图层和调试需求决定是否计算。同步调整蒙皮更新、表面复用与滤波。

## 角色与场景

| 模块 | 适用对象和可交给下游的数据 |
| --- | --- |
| [Skin / Eye](Skin_URP/Documentation~/index.md) · [Hair](Hair_URP/Documentation~/index.md) | 面部 SDF、眼部覆盖、皮肤散射、双瓣发丝高光、前发描边与透明分层 |
| [Cloth](Cloth_URP/Documentation~/index.md) · [Fur](Fur_URP/Documentation~/index.md) | 布料与配件的 GGX、丝向高光和张力响应，短绒毛的壳层覆盖与运动向量 |
| [Environment](Environment_URP/Documentation~/index.md) · [Effect](Effect_URP/Documentation~/index.md) | 场景光照、镜面地台、天空、分层投射、视频屏和灯带 |
| [LWGUI](LWGUI/Documentation~/index.md) | 材质分组、条件显示、搜索、曲线与参数复制。兼容面板由包版本选择 |

## 镜头与演出

[HoUrpExtension](HoUrpExtension/Documentation~/index.md) 将渲染能力拆成 **15 对 Renderer Feature 与 Volume**。按相机选择[表面与区域](HoUrpExtension/Documentation~/FrameData.md)、角色阴影、光追、加权透明与[分层后处理](HoUrpExtension/Documentation~/Post.md)。[后处理效果目录](HoUrpExtension/Documentation~/Effects.md)列出每项需要的输入。

[HoLive](HoLive/Documentation~/index.md) 用设备清单和 [JSON 编排](HoLive/Documentation~/Cues.md) 接管全部或部分舞台。灯面、场景灯、空气光束分别控制。节目屏订阅[机位画面](HoUrpExtension/Documentation~/Output.md)，可以同时保留现场脚本驱动的设备。

[![HoLive 灯具与舞台器材实机画面，点击打开原图](HoLive/Documentation~/equipment-cue.png)](HoLive/Documentation~/equipment-cue.png)

[器材规格与挂点](HoLive/Documentation~/Equipment.md) · [灯格与跟随](HoLive/Documentation~/Cues.md) · [布景与编排样例](HoLive/Samples~/Automation/README.md)

## 工程配套

**[下载 AI 技能](https://github.com/HollowAmeChan/HoShader/releases/latest)**　所有模块共用同页的 `HoShader-Skills-v*.zip`。解压后把需要的文件夹复制到项目根目录的 `.agents/skills/`。材质选 `ho-materials`，相机与后处理选 `ho-urp-extension`，舞台编排选 `ho-live`。含动作编辑器的版本另有 `ho-live-motion`。完整清单见 ZIP 中的 README。

主线使用 Unity 6000.3、Windows、Direct3D 12 与 Render Graph。先显式安装 [Config 17.0.3](https://github.com/HollowAmeChan/HoUrpConfig17.0.3) 与 [HoURP 17.3.0](https://github.com/HollowAmeChan/HoUrp17.3.0)，再按[模块依赖表](Documentation~/integration.md)选择同批 `.tgz`。基础材质可单独使用，光追另需 DXR 支持。

上游角色和镜头来自 [HoTools](https://github.com/HollowAmeChan/HoTools) 与 [HoUnityTools](https://github.com/HollowAmeChan/HoUnityTools/blob/master/Documentation~/index.md)。每包附带 `Documentation~/index.md`，随发行记录保留当时的接口与限制。

[研发资料](docs/README.md) · [AI 技能](AGENTS.md) · [发布与校验](.github/RELEASING.md)

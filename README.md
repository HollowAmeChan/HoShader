# HoShader

**[下载发行包](https://github.com/HollowAmeChan/HoShader/releases/latest)** · **[用 AI 做动画](#ai-animation)** · [功能索引](Documentation~/index.md) · [材质选型](Documentation~/materials.md) · [跨包接入](Documentation~/integration.md) · [主线变化](Documentation~/changes.md)

HoShader 把 **角色材质、相机渲染和舞台演出** 接到同一套 Unity 工程里。角色网格可以把关节张力、皮肤薄度和刘海遮挡交给渲染器，分层后处理可以只命中指定角色的一件衣服。演出端按时间驱动灯组和观众，再将机位画面送回场内大屏。

<a href="Documentation~/integration.md">
  <picture>
    <source media="(max-width: 760px)" srcset="Documentation~/images/rendering-compact.svg">
    <img width="100%" src="Documentation~/images/rendering.svg" alt="从角色、场景和编排数据，到材质、HoLive、渲染扩展与节目画面">
  </picture>
</a>

<a name="ai-animation"></a>

## 用 AI 做动画

手头有 MMD 素材、VRChat 角色、Blender 文件或 Unity 工程，就可以从现有进度开始。把下面的提示词发给能读取指定文件夹、在本机运行 Unity 的 AI 助手（如 Codex）。素材整理和工程配置都可以交给它。

### 推荐提示词

```text
我想用 Ho 渲把电脑里的素材做成动画。你直接动手，我只管提想法、看效果。

先用大白话问我还没说的事。我可以只给个文件夹，其他都答“你定”。
1. 想做什么、发在哪、拍多长？素材或工程在哪？哪些已定稿，哪些能自由发挥？
2. 想做到什么程度？最在意什么？有对标作品或现成参考吗？喜欢哪一点？
3. AI 预算选省着用、均衡还是火力全开？有时间限制吗？

从 https://github.com/HollowAmeChan/HoShader 入手，
按各仓库的 AGENTS.md 和手册配齐所需发行包和 Skills，按需写脚本。
在独立的 Unity 工程里制作。自己从指定目录挑选配套素材，做好适配，保留原件。

默认以最高质量为目标，火力全开，不为省 token 减少试拍和返修。额外付费先问我。
有参考就只借鉴我喜欢的部分。没给参考就围绕现有素材原创，别自行找视频复刻。

先用我的素材试渲关键段落。风格拿不准，就把同一镜头做两版给我看，说说你推荐哪版。
按部位调材质，逐镜调光和后期。自己回看，修正表情、动作和物理问题，复拍对比。
出片前检查音画同步，重开工程试播。交付视频和能换人、换动作、重新渲染的可编辑工程。
```

### 回答模板

把【】里的内容换成自己的情况。没想好的可以写“你定”，也可以跳过整行。

```text
我想做【作品类型】，发到【平台】，成片【时长、横屏或竖屏】。
素材或原工程在【一个或多个文件夹路径】。
请保留【已定稿的造型、动作或镜头】。你可以自由设计【其余部分】。
质量目标是【先试效果 / 正式出片 / 挑战上限】，最在意【希望做好的细节】。
参考是【作品名、图片、视频或无】，我喜欢的是【具体的用光、色彩、节奏等】。
AI 预算选【省着用 / 均衡 / 火力全开】，时间限制是【截止时间或不限】。
```

**一句话回答示例**

> 模型在 `D:\角色`，动作在 `E:\舞蹈`。帮我挑一套拍 30 秒竖屏，保留角色的眼镜，转头时要看清眼神。其他你定，火力全开。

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

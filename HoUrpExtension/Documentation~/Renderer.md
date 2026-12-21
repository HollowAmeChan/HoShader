# Renderer 和 Volume

[安装与第一个效果](../README.md) · [后处理](Post.md) · [切镜和输出](Output.md)

## 先看相机用的是哪套设置

在相机的 Rendering 区域确认 Renderer。使用 Default 时，检查当前质量档的管线资源及其中的默认 Renderer。下表中的名字同时用于 **Add Renderer Feature** 和 **Add Override**。

- 在 Renderer 挂载需要的项。再在相机能看到的 Volume Profile 中添加同名组件。打开组件，勾选「启用」左边的覆盖框，把值切到开启。
- Global Volume 所在 Layer 必须包含在相机的 Volume Mask 中。效果和预期不同时，检查权重、优先级、局部体积范围和管线的默认 Profile。
- 同一个 Renderer 可以服务多台相机。用不同的 Volume 控制效果，不需要给每台相机复制 Renderer。

## 推荐顺序

只挑需要的功能即可。各项仍可拖动，同一渲染时机内提供输入的项要在使用它的项前面。跨时机拖动不会改变透明物与后处理的先后关系。

| 顺序 | 入口 | 用途与配套设置 |
| --- | --- | --- |
| 1 | Ho GeometryData | 几何数据、张力和描边修正。按需挂 Ho Geometry Data Tension 或 Ho Geometry Data Outline Correction |
| 2 | Ho RT | 建立光追场景，供直接光、间接光和光追阴影共享 |
| 3 | Ho Atmosphere | 大气、介质与环境输入。局部范围用 Ho Atmosphere Region |
| 4 | Ho Geometry Buffer | 深度、法线和描边。需要材质属性时再开启「材质表面」，用到天空纹理时开启「天空」 |
| 5 | Ho Region Mask | 表面身份、覆盖率、具名选区和材质限定。在场景中登记可选物体 |
| 6 | Ho GTAO | 使用 Ho Geometry Buffer 的深度和法线生成环境遮蔽，供材质读取 |
| 7 | Ho RTDI | 计算直接光。打开 Ho RT 和材质表面，在 Ho 后处理中加「RTDI 直接光」 |
| 8 | Ho RTGI | 计算间接光。打开 Ho RT 和材质表面，在 Ho 后处理中加「RTGI 间接光」 |
| 9 | Ho SSS | 使用材质表面、区域身份和材质的散射配置处理次表面散射 |
| 10 | Ho VolumeLight | 体积光。在场景中配置 Ho Volume Light Source |
| 11 | Ho RTShadow | 独立计算逐灯光追阴影。按需配置 Ho RT Shadow Receiver 和 Ho RT Shadow Light |
| 12 | Ho Shadows | 组合常规阴影与角色局部阴影，也能接收光追阴影 |
| 13 | Ho Weighted OIT | 加权混合透明物。需要材质支持对应透明通道 |
| 14 | Ho CharacterSpecialization | 角色效果、胶囊遮蔽与边缘光。按需配置 Ho Character Specialization Regions、Ho Capsule AO Emitter / Receiver 或 Ho Character Rim Light |
| 15 | Ho 后处理 | 一个图层列表管理光追混合和普通滤镜。只做全屏调色可以单挂这一项 |

## 几何张力和皮肤散射

**张力**　先在 Renderer 和 Volume 启用 Ho GeometryData。给对象添加 **Rendering → Ho Geometry Data Tension**，指定目标 Skinned Mesh Renderer，点击「生成 / 更新张力参考状态」。弯曲关节，在 Volume 的「调试模式」里分别选「Tension 拉伸」和「Tension 挤压」，检查响应位置。热图可见后，再检查材质的张力开关、目标贴图和强度。更换网格后重新生成参考状态。着色器接入见[按顶点读取张力](../Runtime/Surfaces/GeometryData/Shaders/HoGeometryTension.hlsl)。

**描边**　需要修正时，添加 **Ho Geometry Data Outline Correction**，配置目标并生成修正数据。材质选择对应描边来源。脚本调用 `HoGeometryDataOutlineCorrection.SelectMaterialSource(material, true)` 可以同步支持该来源的材质选项和关键字。

**皮肤散射**　打开 Ho Geometry Buffer 的「材质表面」、Ho Region Mask 和 Ho SSS。登记接收对象，核对材质使用的 Profile 编号与 Ho SSS 中的条目。先固定灯光和 Profile，在黑色薄度图和耳缘局部亮灰之间切换。材质将薄度写入材质数据的 B 通道，0 不产生散射贡献，读取时还要乘 Profile 的倍率并限制到 0–1。可对照[散射实现](../Runtime/Lighting/Subsurface/Resources/HoUrpExtension/HoSubsurfaceScattering.shader)确认覆盖率和有效深度。

## 让色阶只影响角色衣服

1. 在角色根节点添加 **Rendering → Ho Region Mask**。展开「表面登记」检查范围。默认登记本物体及子级，需要缩小时勾选「手动指定范围」。同一个 Renderer 只能归属一个登记组。
2. 点击选区旁的 **+**。把衣服的 Renderer 拖到「选区成员」。若拖入的是父物体，要确保子级已登记，再勾选「展开子级」。同一个表面可以加入多个选区。
3. 「选区名称」用于组内选择。「共享名称」填 `Clothes`，后处理就能按名称找到它。多个角色使用相同共享名称时，场景级查询会一起选中。只处理其中一个角色时给它单独的共享名称。
4. 挂载并启用 **Ho Region Mask**，保持选区查询开启。在 **Ho 后处理** 的「色阶」中开启「遮罩」，来源选「具名选区」，选 `Clothes`。先开「调试」看边缘，再关闭调试调色。

区域采样与相机抗锯齿分开。1× 的边界只有命中或未命中，2× 和 4× 可以表达部分覆盖。镂空衣料需要材质自己的身份通道来执行裁切。通用替代材质只绘制不透明队列，无法恢复原材质的透明裁切。

「具名选区 + 材质限定」还需要 **Ho Geometry Buffer → 材质表面**、角色区域绑定和匹配的材质通道。先用具名选区确认成员，再检查绑定与材质权重。权重 0 表示明确排除。

## 阴影的三个开关

在 **Ho Shadows** 中先打开「启用 Ho Shadows」。两个子开关可以任意组合。

| 常规阴影 | 角色局部阴影 | 结果 |
| --- | --- | --- |
| 关 | 关 | 不生成 Ho 阴影，管线自身的阴影仍按原有设置运行 |
| 开 | 关 | 常规主光、附加灯与已选择的透明接收路径 |
| 关 | 开 | 只建立角色局部图集，向支持的材质提供角色可见度 |
| 开 | 开 | 常规和局部共同作用 |

**角色单开**　让主方向光投射阴影，管线允许主光阴影。给角色加 **Ho Character Shadow**，指定 Ho Region Mask 和「接收选区」。点击「从接收对象计算包围盒」，再用场景手柄为动作留出空间。自动计算只取当前姿态。Ho 不透明材质还要开启 Ho Geometry Buffer 的「材质表面」和 Ho Region Mask，并允许材质接收阴影。

在「角色图集与预览」检查图集、图块和目标视图。同一视图同时请求常规阴影预览和角色预览时，常规预览优先。Scene 可以看常规阴影，同时让 Game 看角色图集。图块缺失时，检查接收范围、相机视锥、图集容量，以及同组是否有重复组件。

**光追阴影**　先开启 Ho RT。单独生产时启用 Ho RTShadow，按需要在 Ho Shadows 的常规阴影中开启「接收光追阴影」。要在 Ho Shadows 内生产时再开「托管光追阴影」。托管生效的相机上独立入口会让出计算。只开角色局部阴影不会顺带启动托管光追。

## 单独控制光束里的阴影

先在 Volume 里开启 Ho Atmosphere 和 Ho VolumeLight，放置 Ho Atmosphere Region。点光源和聚光灯需要在同一个物体上添加 **Ho Volume Light Source**。直接在这个组件上选「质量」，每盏灯可以单独设置。

- **HD** 保留遮挡物切出光束的效果。灯光要开启阴影，且灯光和组件的阴影强度都大于 0。只想淡出空气里的阴影，可以把组件的「阴影强度」调到 0，此时会跳过这盏灯的体积阴影捕获。
- **SD** 跳过灯光方向的遮挡，保留原本的采样步数、光束范围和相机深度。适合没有明显遮挡的补光。选用前请检查角色经过光束、墙面遮光和镜头移动时是否漏光。

两种设置都保留物体表面的投影。主方向光沿用管线的实时阴影图。「无阴影贡献」是太阳体积光的调试视图。当前版本实时计算空气里的散射，不会从 Unity 烘焙的光照贴图中恢复光束。

## 光追直接光和间接光

Ho RTDI 和 Ho RTGI 可以分别挂载、调整顺序和开关。两项同时启用时，同一台相机只整理一次当前帧的材质和法线。两项各自保留采样历史与降噪结果。切镜后在下一次渲染前调用 `HoUrpExtension.CameraOutput.HoCameraHistory.Cut(camera)`，避免沿用上一镜头的历史。

如果 RTDI 只有一盏可采样的解析灯，且没有参与采样的环境光，它会直接计算这盏灯的贡献和遮挡。此时选择三样本或开启降噪都不会额外运行多光源采样和 RELAX。加入第二盏灯或让环境光参与采样后，原设置自动恢复。头发和衣料的透明裁切仍按材质判定。

要把结果叠到画面上，在 Ho 后处理中分别添加「RTDI 直接光」和「RTGI 间接光」。单独启用 Ho RTShadow 不会打开这两项。

## 平面反射的镜中阴影

在 **Ho Planar Reflection Probe → 捕获设置 → 镜中阴影** 里逐个设置。需要配套的 HoURP 17.3（含 `SingleCameraShadowMode`）。同一个镜头里的地板和水面可以用不同档位。

- **全部阴影** 是默认值，沿用管线、灯光和 Volume 的设置。
- **仅主灯阴影** 保留主方向光的实时阴影，跳过附加灯阴影和角色局部阴影。没有可投影的主灯时，镜中不绘制实时阴影。
- **无阴影** 跳过镜中实时阴影。灯光照明、烘焙阴影和主相机画面中的直接投影仍然保留。

先在实际镜头中查看镜里的脚底、裙摆和地面接触处，再决定是否降低档位。

## 排查没有画面的情况

- **GTAO 没变化**　先看几何视图中的深度和法线，再看 GTAO 预览。检查材质是否读取遮蔽，确认没有误开「仅发布 AO 纹理」。
- **材质信息空白**　先检查材质是否实现对应通道。「始终输出材质数值」适合未声明输入需求的自定义效果。常规使用保持按需生成即可。
- **光追能看到调试图，成片没变化**　检查 Ho 后处理是否开启、是否添加相应的直接光或间接光图层，以及混合强度和接收范围。
- **某台相机一直有调试图**　分别检查该效果的场景视图、游戏视图和对应 Volume 配置。出片前关掉预览。

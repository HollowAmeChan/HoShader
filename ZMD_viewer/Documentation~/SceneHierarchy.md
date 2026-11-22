# 正式场景层级

`Assets/EndfieldPreview/EndministratorPreview.unity` 是唯一正式预览场景。正式场景只保留
角色、舞台和渲染依赖。唯一 Viewer 工程只保留 Player 构建与维护报告；
可复用测试源码和其他本机研究输出留在 `Tests~`，退役试验工程集中在本地归档中。

场景根按下面的结构组织：

```text
ZMD Viewer
├─ Characters
│  ├─ Endministrator
│  │  ├─ Actor
│  │  │  └─ Endfield native presentation frame
│  │  ├─ Preview Controls
│  │  │  └─ Endministrator preview controls
│  │  └─ Preview Camera
│  │     └─ Endministrator preview camera
│  ├─ Seraph
│  │  ├─ Actor
│  │  ├─ Preview Controls
│  │  └─ Preview Camera
│  ├─ Laevatain
│  ├─ Yvonne
│  ├─ Pelica
│  ├─ Lifeng
│  ├─ Ardelia
│  └─ Gilberta
├─ Stage
├─ Lighting
├─ Rendering
└─ UI
```

每个角色组只负责场景外层对象。角色 prefab 内部的骨架、网格、蒙皮、Magica
Cloth 组件和动画路径保持原样，不能通过手工拖动骨骼来“整理”。管理员的
`Endfield native presentation frame` 是其捕获坐标基准，必须和管理员根一起移动；
角色都使用相同的 `Actor`、`Preview Controls`、`Preview Camera` 外层结构，原始
角色根或动作组件作为对应分组下的对象保留其名字。

可重复运行编辑器菜单 `HoShader/Endfield Viewer/Organize formal scene hierarchy`。
命令保存并重开唯一正式场景，报告写入本地忽略目录
`TestResults/Maintenance/scene-hierarchy.json`。报告中的剩余根对象表示尚未分类的
本地对象，不能在没有来源证据的情况下自动删除。

# BREAK_URP 只读清单结果

2026-11-26。执行的是 `scan_project.py`，没有启动生产 Editor，没有写入工程资产。实际完整 JSON、CSV、引用清单和备份位于 `D:/Temp/ho-specialized-upm-stage4a-20261126/`。

## 当前证据

| 项目 | 数量／结论 |
| --- | --- |
| Assets 材质 | 1,415 个；其中 167 个引用当前八种 lilToon 材质 Shader |
| 内嵌 Packages 材质 | 另 21 个，单独登记，不计入上述 Assets 数量 |
| 场景／Prefab | Assets 95／64 个；内嵌包另 9 个，共解析 168 个文本文件 |
| 引用 | 331 个序列化 Renderer 材质槽、95 个 Prefab 材质覆盖、1,061 个模型材质重映射记录 |
| lilToon 材质用途 | 142 个有上述文本引用；其中 62 个具有直接 Renderer 槽，25 个没有找到文本引用 |
| Ho 部件信息 | 15 个 lilToon 材质关联到序列化 Ho 部件候选；标签不是逐材质类别，不能把多槽 Body 整体判成皮肤 |
| 模型导入 | 扫描 924 个 Assets 模型 meta 与 1 个内嵌包模型 meta；其中 92 个 PMX，11 个没有保存 materialProfile，当前隐式默认仍为旧 profile 0 |
| 非 `.mat` 引用 | 39 条／19 个 GUID：8 条为 Unity 内置材质；31 条指向 17 个在 Assets／内嵌包 meta 中未找到的 GUID。没有将这些缺失 GUID 冒充二进制内嵌材质 |
| 动画绑定 | 对 Assets／内嵌包 `.anim` 的材质属性和材质数组绑定声明搜索，本次找到 0 条；不代表运行时代码没有材质写入 |
| 解析异常 | 0 个 |

当前暂定目标是 Cloth 38、Environment 1、Skin（含 Eye）34、Hair 22，剩余 72 个未归属。**全部 `readyToApply=false`。** 这些是供复核的候选，不是批量执行授权；Body、UV1～UV8、Machine、测试材质与未引用变体等需要真实用途核对。

`WTD_s_M_Head.mat` 明确存在跨角色用途：部分单槽 Renderer 为 Face／Body，另有 Eye 标签的眼睫。清单已保留每个引用的角色线索并标记 `requiresPerSlotVariantReview`。不能将此共享材质直接全局替换成 Eye Shader；需在 Unity 中核对各槽，必要时保留原 GUID 并建立专用派生材质及显式重绑定。

## 保存项与退役字段

八个现役源 Shader 的属性声明共计不透明／裁切 320 项、透明 345 项；清单按当前声明提供有效输入候选，并另外保存全部历史数据。具体发现：`_UseHair` 有 2 个非零保存项、`_UseBumpMap` 有 75 个、`_UseMatCap2nd` 有 5 个，但这些字段在现役源 Shader 中均未声明，不能据此恢复功能。声明中的开关也须结合其它门控、强度、关键字和生产者判断。

## 恢复与验证

- `lil-materials-original.zip`：334 个文件，167 对 `.mat` 与 `.mat.meta`。SHA-256：`7352e4973e030bed47da21cf173ae3384656a5b252ad6dea8f0470369b4b2e5f`。
- `lil-reference-assets-original.zip`：92 个关联场景／Prefab／meta 文件，包含 11 个隐式旧 PMX 配置。SHA-256：`4d1a9e81a0b9f686d02f7db4cd5c98bd014a4e5dae9bea752fdf1fc9578960e4`。
- 已逐文件核对两份 ZIP 的成员哈希与当前源文件；167 个映射 GUID 唯一。备份不会因重复扫描而覆盖不同的原始状态。
- 9 个边界测试通过：父子对象路径、Prefab 材质覆盖、退役字段、纯文件名与多槽 Body 防误判、共享 Head／Eye 材质、关闭丝光不据旗标分类、Unity 数字字符串、隐式 PMX 默认、原始字节备份保护。

尚须进行 AssetDatabase／Importer 子资产、Prefab 继承、外部包缓存和运行时路径的原生核对。二进制 FBX／PMX 的实际导入材质与 fileID 并未由此文本扫描完全证明；11 个 PMX 的虚拟子材质数量也不能从其文件名推算。生产迁移前仍须形成复核后的分批映射、原生依赖检查和逐资产当前哈希校验。

# 换角、换装后的实际网格回读

在工程副本验证修改和撤回。目标是分清原来就有的接触、修改后新增的相交、间隙变小和撤回失败。最终服装、演员、站位、动作组合或物理设置一变，就用那套装配重新取基准。不要拿身高缩放、代理球、手骨距离或其他角色的成功记录代替。

## 先固定比较条件

1. 找到真实播放入口、节目帧率、时间换算、演员槽及目的机位。用[定位记录](dynamics.md)核对当前动作来源。记录选角、Avatar、材质可见性、服装部件、道具、角色父节点、舞台地面、辅助骨、表情、模拟和录制状态。不要把角色名等同于舞位。
2. 每种装配分别取 `before`、`after`、`undo`，最后一项是从修改版本真正撤回再读。选角改变时重做快照和指令。参见[局部层](layers.md)与[撤回](versions.md)。保持同一场地、镜头、时间、预热与采样顺序。遮挡段和已知接触先看原版。覆盖手靠近、接触、离开、剪辑边界和保护段。快速动作另取半帧或更高采样。
3. 用最终绑定的骨架重采走位，按宿主顺序执行 IK、辅助骨和接地。角色都更新完后再取世界坐标。检查脚底时记录未经修正的高度和接地后的结果。实际落地、空中舞步与底面穿地要分开。脚底横向打滑还要在已知支撑段看脚尖和后跟轨迹。
4. 有布料或头发物理时，按演出预热并顺放到采样帧，在模拟写完后取样。回跳测试从同一预热点重放。骨架蒙皮、实时模拟和着色器顶点变形分别说明。只跑无图形验证时也可定位风险帧，成片结论还需同机位复看。

## 由 AI 在独立工程接入

将 [HoMotionSurface.cs.txt](../scripts/HoMotionSurface.cs.txt) 和 [HoMotionGeometry.cs.txt](../scripts/HoMotionGeometry.cs.txt) 复制到副本的临时 `Assets/Editor/`，去掉 `.txt`。不改运行时包。通过工程已有的采样方法填入下面的变量。脚本不会自动播放、切装、分辨角色、运行物理或保存场景。

```csharp
using (var capture = new HoMotionSurface(newDirectory, setupId, variant, 60,
    floorY: stageFloorY, limitMm: 25)) {
    capture.Add("lead.left", body, actor.GetBoneTransform(HumanBodyBones.LeftHand));
    capture.Add("lead.face", face);
    foreach (var r in activeHair) capture.Add("lead.hair", r);
    foreach (var r in activeSleeves) capture.Add("lead.sleeves", r);
    capture.Add("lead.soles", shoes);
    capture.Add("peer.hand", peerBody, peer.GetBoneTransform(HumanBodyBones.RightHand));
    capture.Compare("face", "lead.left", "lead.face");
    capture.Compare("hair", "lead.left", "lead.hair");
    capture.Compare("cuffs", "lead.left", "lead.sleeves");
    capture.Compare("other", "lead.left", "peer.hand");
    capture.Compare("floor", "lead.soles");
    foreach (int frame in absoluteFrames) {
        SampleFinalPose(frame / 60d);
        capture.Capture(frame);
    }
    capture.Complete();
}
```

- `setupId` 包含这组实际选角、服装、演出、物理与采样设置的版本标识，三份一致。`variant` 是各自不同的状态标识。不要依赖显示名验证内容。时钟用分子、分母，例如 30000、1001，取样时同样使用有理数换算。
- 在层级里核对实际启用的 SkinnedMeshRenderer 或具备 MeshFilter 的 MeshRenderer。可对同一区域重复 `Add`，顺序固定。选择骨骼时只保留三个顶点的最大权重骨都属于该骨或后代的三角形。用明确的手、指、脚或鞋底区域。接缝混权过渡可能被排除。穿戴物、手持道具、宽袖、袖带、邻人衣物单列。未穿外衣的装配去掉相关区域和查询，并列出覆盖差异。不可见的身体内层不要加入。
- 所有网格应为三角形，拓扑和可见状态要固定。角色在采样中途换装时分段记录。检查位置、缩放与单位，1 个世界单位按 1 米算。地面查询是减去水平面高度的有符号最小值，阶梯、斜坡直接取实际地表网格另验。
- 使用新目录写入 `index.json` 与 `world.f32`。后者是逐帧、按登记顺序排列的小端 float32 XYZ，每份约需 `12 × 登记顶点数 × 帧数` 字节。先短段筛查。重复登记的顶点重复计数。大文件含角色几何，仅在本地工作区保存，需要时先留报告和对应帧。不要打进技能或安装包。

## 手已靠脸时拆到各指

整只手有一处接触时，同一帧另一根手指碰到新位置也可能归入 `retained`。遇到托脸、拢发或持物先保留整手比较，再按手指分开测。以下代码放在登记区域之后、首次 `Capture` 之前。示例假设已经登记 `lead.hair` 和 `lead.face`。按实际演员补齐手袖、眼镜、邻人和手持物。

```csharp
foreach (var name in new[] { "Thumb", "Index", "Middle", "Ring", "Little" })
{
    var bone = (HumanBodyBones)System.Enum.Parse(typeof(HumanBodyBones), "Left" + name + "Proximal");
    var key = "lead.left." + name;
    capture.Add(key, body, actor.GetBoneTransform(bone));
    capture.Compare(key + ".hair", key, "lead.hair");
    capture.Compare(key + ".face", key, "lead.face");
}
```

从相同的演出时钟把采样频率翻倍，例如从 60 Hz 提至 120 Hz 时原来的第 5540 帧对应第 11080 帧。重新采真实姿势。若新增接触集中在几根手指，保留这些手指的[原局部旋转](layers.md)再测。用原来就接触的部位当作风险清单，局部相交深度与是否在画面可见另行检查。

## 同机位出图时复核帧同步

在编辑器同一次调用里连续跳播并调用 `Camera.Render()`，可能出现骨架和 `BakeMesh` 已经前进，画面却停在旧姿势的情况。先试两帧差异足够大的动作，再做长段。独立取样场景可对实际出镜的 `SkinnedMeshRenderer` 设置 `forceMatrixRecalculationPerRender = true` 和 `updateWhenOffscreen = true`。只在验证副本生效。不要将这两个设置写入正式角色或预制件。

- 在同一机位记录腕骨和各节指骨的 `Camera.WorldToViewportPoint`，核对可见的手型与骨骼投影。姿势完全被袖口挡住时补一个侧面和不遮手的对照时点。
- 如果仍不同步，分开编辑器更新帧再拍。布料和头发模拟必须按统一步长完整预热。查跳播与顺放的顶点位置、相交标记、相机和时间，不能用截图文件相同或不同代替这些检查。

## 对比并回看

```powershell
$R = '.agents/skills/ho-live-motion/scripts/motion_review.py'
python -B $R work/before work/after --undo work/undo --expect lead.left --fixed peer.hand --fixed lead.soles --near-mm 3 --strict
```

只读取本地文件，用 Python 3.11+ 与 NumPy。另用 `--protect 100 110` 要求第 100 至 109 帧全部保持原样，用 `--contact other 110 116` 标记已知的接触。帧号均为本次输出采样率的绝对帧，右端不含。保护和接触区间要求逐帧覆盖。多组条件可重复传参。

- 先查 `regions` 中每个部位的实际角色和衣物路径，再查 `ok`、`errors`、`changes` 和 `rollback.matched`。缺角色部件、采样条件不一致、指定区域未动、保护范围变化、撤回偏差都要先处理。没有撤回数据时 `rollback` 为空。默认位移容差为 0.05 毫米，可用 `--tolerance-mm` 调整。
- `pairs` 各项的 `introduced`、`retained`、`cleared` 是新增、原有且仍在、消失的相交帧段。地面项按低于地面超过容差处理。先看 `reviewFrames` 和 `retainedFrames`。其中 `changedContactFrames` 汇总各项 `retainedWhileMoving`，即原本相交、改后仍相交且至少一侧区域有顶点移动超过容差的时点。优先在这些时点细分手指或衣物，不能从整组标记判断相交是否加重。近距离是提醒，`closerNear` 表示进一步靠近，`contactGap` 表示计划接触但超过近距阈值。阈值按手势选择。故意触碰也要看相交情况。默认 `ok` 只反映比较与约束，`--strict` 也会因新增风险而失败。它不会消除原有问题。
- 只判断采样时刻的三角形横穿。相切、共面、边界相接以及完全包在内部的物体无法据此定性。零间隙、材质裁剪、物理、指定区域以外的部位与帧间运动要复看。距离超过搜索半径时报告 `atLeastMm`。单个组合在同一帧有多处相交时，进一步按手指或衣料分区。
- 对同一问题帧和前后帧保存同机位的原版、改版、撤回画面，需要时加侧视。交付每套装配的样本范围、部位、原有与新增帧、修正后复验和未覆盖项。只改需要修的那层，换角或换装后从本页开头重验。

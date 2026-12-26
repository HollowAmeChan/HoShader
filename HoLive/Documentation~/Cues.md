# 演出编排协议 v1

[HoLive 手册](index.md) · [字段校验文件](HoLiveCue.schema.json) · [可导入的三张编排表](../Samples~/Automation/README.md)

同一张表只有一种绑定方式。表定义设备使用权和绝对帧上的完整状态。舞台设备可由程序生成、从库存拖入或由原工程提供，编排不会创建物体或修改源文件。

## 绑定入口

| 模式 | 输入约定 | 运行接口 |
| --- | --- | --- |
| 手动分组 | `channel.group` 匹配 `HoGroup.id`。省略通道的 `fixtures`、`audience` 数组。各组可有自己的 `follow` | `rig.Load(json)` 或 `rig.Bind(newSheet)`。坐标系为 `stageSpace`，未指定时取 Rig 自身 |
| 按地址 | 每个通道显式列出至少一组有序地址。`group` 是唯一的通道名，无需匹配 Inspector 的组名 | `rig.LoadByAddress(json, stageRoot, follow)`。坐标系为 `stageRoot`，跟随目标由本次加载的各通道共用 |

`Performance Rig → Cues` 在 `OnEnable` 中调用 `Load`，只接受手动分组表。按地址模式将该字段留空，在设备创建完毕后显式加载。`LoadByAddress` 不改序列化的 `groups`、`stageSpace`。切回 `Load` 后重新使用手动组。

### 导出场馆清单

`HoLive.Control.HoLiveInventory.Capture(stageRoot)` 递归收集停用对象，按地址排序。将 `JsonUtility.ToJson(inventory, true)` 的结果连同 [Schema](HoLiveCue.schema.json) 和目标节拍交给生成器。**清单描述设备，编排描述动作**，两份 JSON 结构不同。

| 列表 | 字段及语义 |
| --- | --- |
| `fixtures[]` | `address`、`model`、`output`、`cells`、`active`、`position`、`up`。末两项是相对根的局部位置和基座上向。`output` 由实际挂载的组件决定 |
| `audience[]` | `address`、`rows`、`columns`、`people`、`sticks`、`position`、`forward`、`distant`、`active`、`generated`。未生成网格时人数与棒数均为 0 |

灯具与应援区各有独立地址空间，名称按大小写精确匹配。导出清单要求同类设备的地址全部非空且唯一。加载局部编排时只检查本表用到的地址是否存在且唯一。返回清单的排序不会改写通道内数组的次序。

### 最小按地址片段

下表可用于 [HoLiveExample](../Samples~/Automation/HoLiveExample.cs) 创建的场馆。两盏灯共用一组，左右颜色在第 90 帧开始交换，15 帧后完成。其他四灯和应援区仍由场馆自行控制。

```json
{
  "version": 1,
  "fps": 30,
  "bpm": 120,
  "channels": [
    {
      "group": "edges",
      "fixtures": ["front-01", "front-06"],
      "keys": [
        {"frame": 0, "primary": "#FF8822", "secondary": "#2299FF"},
        {"frame": 90, "fade": 15, "primary": "#2299FF", "secondary": "#FF8822"}
      ]
    }
  ]
}
```

```csharp
// rig、library、stageRoot、performer 由宿主提供。json 为编排文本。
rig.library = library;
rig.autoPlay = false;
rig.LoadByAddress(json, stageRoot, performer);
rig.SetFrame(105);
```

## 时间与键值

- `version` 固定 1。严格格式要求 `fps`、`bpm` 至少 0.001。`beatZero` 默认 0，以秒表示第一个拍点，允许负数。第 `f` 帧的秒数为 `f / fps`，拍数为 `(seconds - beatZero) × bpm / 60`。
- `channels` 非空，`group` 非空且全表唯一。每条 `keys` 从第 0 帧开始，`frame` 是非负递增整数。首键 `fade` 为 0，其他键满足 `frame + fade ≤ 下一键.frame`。最后一键不会自动停表，周期运动继续。
- 每键独立取默认值。新键的 `fade` 从该键起使过渡比例按 SmoothStep 从 0 到 1。瞄准比较的是前后两键在**当前时间**各自求出的目标。`gobo`、`stabilize`、灯格图案、观众动作类型和运动节拍在新键首帧切换。
- `SetFrame(int)` 使用表内帧率。`Sample(double)` 传秒，可对接不同帧率的音轨、视频或出图程序。二者均将负输入截到 0。`autoPlay` 在 `LateUpdate` 按 `Time.deltaTime` 前进。热换表不会主动倒回开头，需要时显式 `SetFrame(0)`。

## 灯光与运动字段

| 字段 | 缺省值 | 求值规则 |
| --- | --- | --- |
| `primary`、`secondary` | `#38DAFF`、`#FFC05B` | 六位 HTML 色转线性。按灯序渐变，单灯取两色中点，需要纯色时两端填同色 |
| `aim`、`center`、`radius` | `Fixed`、零向量、零向量 | 向量对象用 `x`、`y`、`z`，缺失分量为 0。默认相对舞台局部坐标 |
| `period`、`phase`、`stagger`、`spread` | 4、0、0、0 | 周期单位为拍，最短 0.05 拍。相位和逐灯偏移按周期份额，展开量按局部距离 |
| `intensity`、`surface`、`air`、`lens` | 1、38、350、3 | 非负。总增益与脉冲、追逐一起作用于表面灯和镜片。空气倍率另算，底层 Light 熄灭时无光柱 |
| `angle`、`inner`、`airAngle` | 10、0.66、0 | 外角 1–170°，实际 Spot 最低 2.6°。内锥比例 0–1。空气外角 0 跟随 Light，正值至 170° |
| `pulse`、`chase` | 0、0 | 0–1。灯光脉冲按单拍，追逐按 `period`，序号从 0 起除以灯数 |
| `gobo`、`roll`、`spin` | −1、0、0 | −1 关闭。库存 0–3 对应横纹、扇形、点阵、光环。图案旋转为初始角加拍数乘每拍度数 |
| `stabilize` | true | 补偿极窄束的轴心衰减 |
| `cellMask`、`cellAlt` | −1、0 | 亮灯和副色位图，最低位是第 0 格。−1 只用于亮灯位图，表示全亮。普通值范围 0–33554431 |
| `cellColor`、`cellStep`、`cellMix` | `#FFFFFF`、0、1 | 副色、每拍循环移动格数、混合量 0–1。按绝对拍数乘速度向零取整，可负向追逐。只写光学面 |

### 瞄准模式

令 `u` 为从首灯到尾灯的归一化位置，单灯为 0.5。令 `a = 2u − 1`，`s`、`c` 分别为相位 `Beat / period + phase + stagger × u` 乘 2π 的正弦与余弦。下表列出加在 `center` 上的偏移，`x, y, z` 取自 `radius`。

| `aim` | 目标偏移或位置 |
| --- | --- |
| `Fixed` | 无偏移 |
| `Crossing` | `(a × (spread + x × s), y × c, z × s)` |
| `Fan` | `(a × (spread + x × c), y × s, z)` |
| `Parallel` | `(a × spread + x × s, y, z)` |
| `Orbit` | `(a × spread + x × c, y, z × s)` |
| `Audience` | `(a × (spread + x × s), y × c, z)` |
| `Follow` | 世界位置 `follow.position + basis.rotation * center`，不再乘舞台缩放 |

## 应援字段

| 字段 | 缺省值 | 求值规则 |
| --- | --- | --- |
| `call` | `Sway` | `Still`、`Sway`、`Pump`、`Wave`、`Jump` |
| `audience` | 2 | 键内非负数，乘 `intensity` 得光棒增益。通道上的同名字段则为应援区地址数组 |
| `motion`、`sync`、`alternate` | 1、0.7、0.18 | 幅度 0–2，同步度与副色比例 0–1 |
| `seatWave`、`rowWave` | 0.6、0.15 | 横向和排间相位差。`stagger` 在多个应援区间按顺序分配 |

## 校验、热换表与故障范围

1. 用 JSON Schema 2020-12 检查字段拼写、模式大小写、颜色、上下界和通道格式。Unity `JsonUtility` 会忽略未知字段，不能替代严格校验。
2. [HoCueSheet](../Runtime/Control/HoCueSheet.cs) 校验帧序、过渡、有限数值与枚举。[HoLiveRig](../Runtime/Control/HoLiveRig.cs) 在绑定时验证非空组、唯一成员、跟随目标和图案索引。`Follow` 只在该组有灯具时要求目标。一个设备不能被两条通道同时写入。
3. 使用新 JSON 或全新的 `HoCueSheet` 对象。解析或绑定抛错时旧绑定保留。直接就地修改 `rig.Sheet` 的字段无法回滚。运行中图案丢失只会熄灭受影响组的灯，应援仍采样。过渡期仍需用到的跟随目标销毁时也会熄灯。
4. `rig.Controls(device)` 对已绑定的停用设备也返回真。换表后不在新表中的设备保留最后输出，现场脚本需要恢复控制或显式 `Blackout()`。同一帧仅让一个主时钟写入同一设备。

**复查点**　上例 `90 / 30 = 3` 秒，正好第 6 拍。第 90 帧仍为旧颜色，第 105 帧为交换后的颜色。再定位至第 0 帧应恢复初始颜色。比较运动矢量或换机画面时另查[历史重置](Rendering.md#运动历史和硬切)。

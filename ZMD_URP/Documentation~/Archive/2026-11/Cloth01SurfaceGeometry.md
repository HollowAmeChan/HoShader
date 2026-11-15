# Cloth01 接缝与原始切线恢复

日期：2026-11-15。此工作针对普通材质的几何输入，不增加 Renderer Feature，也不修改基础色、光照、反射强度或后处理来补偿输入错误。

## 已完成的隔离导入实验

原始 FBX 的 Cloth01 保留了源网格正确的法线、UV 和有向三角形。实际 Unity 焊接导入把部分重合顶点合并，导致角点读取另一源顶点的属性。仅按贴图绑定数量检查无法发现这个问题；在已合并网格上强行选择一个原切线，也不能恢复所有角点。

`EndfieldCloth01ImportProbe` 复制完全相同的 FBX 与导入元数据，只替换副本 GUID 并将副本 `weldVertices` 从1改为0。原 FBX、原 importer、保存场景和现有材质均未修改。实际运行 `Cloth01ImportProbe-20261115-045801` 与独立离线复核结果如下：

| 项目 | 当前原导入 A | 关闭焊接的隔离副本 B |
|---|---:|---:|
| 源网格顶点 | 27314 | 27314 |
| 实际导入顶点 | 27301 | 27317 |
| 有向三角形 | 33998 | 33998 |
| 法线不匹配角点 | 9 | 0 |
| UV 不匹配角点 | 14 | 0 |
| 需要多个不同原 packed basis 的导入顶点 | 16 | 0 |
| 未引用导入顶点 | 0 | 0 |

B 的101994个角点全部有精确的源位置/有向拓扑/UV对应，归一化法线最大分量误差约 `7.2131e-8`，低于既有 `16×float32 unit roundoff` 界。顶点数量本身不是通过依据，也没有强行把导入结果凑成源顶点数。

A/B 逐源角点、按完整骨骼路径比对的权重及 float 位值全部一致；骨骼顺序、rootBone、bindposes、renderer/model frame、bounds 和其余 Position/BlendWeight/BlendIndices 流对应一致，blendshape 均为0。未用原 FBX 的 raw Cluster 权重取代 Unity 既有筛权/归一化结果。

旧 A 的625个顶点至少有一个角点的 Mikk 切线与原数学解码方向相差大于5°，最大约179.686°；这只是输入差异，不是最终画面改善幅度。B 导入器仍生成 Mikk 切线，必须另建 Mesh clone 仅替换 T，才能恢复原切线输入。

## 接入与验收约束

隔离 helper 为 `Tests~/ZMD_URP/Editor/EndfieldOriginalCloth01Tangents.cs`，由独立 opt-in DTO `ProjectSettings/EndfieldCloth01TangentsInputs.json` 驱动。必须核对源与副本的文件身份、原生数据、A/B报告和独立审查，不能仅凭网格名称放行。目标资产为 `Assets/EndfieldPreview/Meshes/S_actor_endminf_cloth_01_lod0_NativeTangents.asset`，沿用原 renderer 的骨骼绑定。

快照须同时保留原焊接 FBX 的身份和已验证的 B 基础网格身份。Cloth01 的 `nonTangentStaticGeometryMatchesOriginal` 应为 false，`nonTangentStaticGeometryMatchesVerifiedBase` 应为 true；法线/UV 的有意恢复不能误记为与旧焊接网格全部相同。其余四个已恢复网格仍要求非 T 数据与原导入网格完全一致。

原始切线沿用经过验证的 packed-VS 数学解码和 `(-x,z,y)` 坐标变换，double 计算后转 float32；这不等于原 GPU float32 每步运算逐位一致。源姿态、实时灯光/参数、原后处理和最终游戏同帧效果仍分别验收。

## 实际接入、重开与画面对照

`Cloth01SurfacePreview-20261115-051128` 已完成实际 Unity 构建。helper 返回 `PASS_CLOTH01_NATIVE_BASIS_CLONE`，保存的 renderer 使用27317顶点的独立 clone；全部源角点、唯一 packed basis、蒙皮兼容、非T数据未改及原/副本文件未改检查通过，新T最大分量误差和W差均为0。完整预览完成24幅输出、三段动作及 Forward/Forward+/Deferred 检查，未出现错误粉色或非有限输出，仍为零自定义 Feature、投射阴影关闭。

`Cloth01SurfaceReload-20261115-051435` 从保存场景重新启动：控制器32检查、HairT95检查、重开52检查及2次camera request通过。前后raw误差0，全部受监控文件未改，scene仍clean。独立离线验证直接解析落盘Mesh全部非T语义流、raw indices、156个bindposes和零blendshape，与B精确一致；T与原数学解码侧车一致，再与这次实际重开的P/N/UV/T/indices及scene引用交叉。其余四份完整clone资产与此前独立审查的SHA完全相同。

与 `SurfacePriorityPreview-20261115-043714` 对照时，五份相机、源灯、palette、head和presentation合同逐字节一致。13份actor/overlay材质、2份场景材质、照明profile和cubemap也逐字节一致。`StudioVolume.asset`并非全文件相同：仅持久Tonemapping子资产的local fileID和对应profile引用成对改变，其余字节/Neutral设置一致；保留首次严格字节检查的false结果及后续精确差异报告。

实际打开两视图、同躯干裁剪对照、动作中点及重开图。Cloth01修复产生局部高光变化，portrait全幅scene-linear RGB MAE为`9.65844e-5`、source-camera为`2.61776e-5`，alpha差均为0。全幅均值会稀释局部差异，不是原游戏误差或改善比例；肉眼整体变化很小。默认Neutral仍是临时显示，原LUT/Bloom、同帧照明/姿态与最终材质颜色均未据此验收。

## 本机证据

所有原始资源、完整报告和中间产物保留在忽略目录：

| 文件 | SHA256 |
|---|---|
| `UnityProject/TestResults/Cloth01ImportProbe-20261115-045801/cloth01-import-probe.json` | `BC2E36F254133D0B7A6E65CA09789FCFB0587ACFACA342F74A58BDAF3F45CD55` |
| `Research/SurfaceChannelAudit_20261115/cloth01-no-weld-independent-audit-045801.json` | `5A62342BF04FBE6E9A2ACBC288942A34FC94ED4365D761B05C3704D1BE619D25` |
| `ProjectSettings/EndfieldCloth01TangentsInputs.json` | `2B204DF808B5FE523430E391246EC846CEB169291DB6A545E1FE2976D1BA1F14` |
| B 的27317条原切线侧车 | `ED8503B694933A1C6B0B87D48F6105AC4EE48A5747C14A0DDE32C782F7A56202` |
| `Cloth01SurfacePreview-20261115-051128/original-cloth01-tangents-import.json` | `CDFE57C4F21681A0D819001E7138EA619484B87298334C8BA375306F378555E1` |
| `Cloth01SurfaceReload-20261115-051435/surface-preview-reload.json` | `8FC39410100AAAA168FC33D88D0042D127ACCE4E9EA7ECC205B9313FC4F0C7B1` |
| `Cloth01SurfaceReload-20261115-051435/static-mesh-tangents/manifest.json` | `7A4186E887D6AF273C30E62F35C360B33E888F4E44F8E8C535DBB4768FD9F7D2` |
| `Research/SurfaceChannelAudit_20261115/cloth01-saved-reload-independent-051435.json` | `98CC4E5FECCA2CBB8C71EEAB24E6E031B66D586B5F035946A2B390945388360E` |
| `Research/SurfaceChannelAudit_20261115/four-clones-unchanged-after-cloth01-051435.json` | `F3F665A0F223C650A328F567DF3D68316AF6669B667DC0E7FA7AFD2C94F39657` |
| `Cloth01SurfaceComparison-20261115-0517/differences.json` | `B6758DE036F47CE749930C87B275D6DED1015A02FDA52CB477ECBCA72F48A3E6` |
| `Research/SurfaceChannelAudit_20261115/cloth01-presentation-identity-followup-051435.json` | `472D778CBE856ABB0252845A49A2C7DCE968EF5A40946E9945CEB4948FD7A797` |

无前缀的运行报告相对`UnityProject/TestResults/`；输入DTO相对隔离工程。比较图为`Cloth01SurfaceComparison-20261115-0517/cloth01-neutral-before-after.png`。这些报告和原资源不进入UPM。

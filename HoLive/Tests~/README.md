# Unity 批处理检查

准备独立的 GPU 测试工程，按[接入说明](../README.md#接入-ho-渲)引用同一批 HoUrpExtension、Effect URP、Environment URP 和 HoLive。使用 HoURP 17.3、Render Graph、线性空间与逐像素附加光。将下列检查对应的 .cs 复制到测试工程 `Assets/Editor`，使用未打开的工程，依次运行以下命令。`$Unity` 和 `$Project` 分别为编辑器路径与工程目录。

```powershell
foreach ($method in 'HoFixtureChecks','HoFixtureLensChecks','HoLiveGlareChecks','HoStructureChecks','HoPropChecks','HoLiveOutputChecks','HoLiveControlChecks') {
    & $Unity -batchmode -force-d3d12 -projectPath $Project -executeMethod "$method.Run" -fixtureOut "Review/$method" -logFile "$Project/$method.log" -quit
    if ($LASTEXITCODE -ne 0) { throw $method }
}
& $Unity -batchmode -force-d3d12 -projectPath $Project -executeMethod HoLiveControlChecks.RunHold -fixtureOut Review/AudienceHold -logFile "$Project/AudienceHold.log"
if ($LASTEXITCODE -ne 0) { throw 'AudienceHold' }
```

- `HoFixtureChecks` 检查网格、挂点、光轴、熄灯、材质、预制件和实际渲染。也检查单灯和灯架的中性白初始状态。还会检查全部 84 组网格的灯珠编号连续性，并在 21 种灯具上逐颗读取 GPU 像素，验证双色、灭灯、移位、复位。可选 `-bakeStock` 会覆盖可写包中的器材库，验证已发布资源时省略。
- `HoFixtureLensChecks` 检查 84 种灯头配置的镜片位置、口径、朝向和发光状态，覆盖没有空气光的镜片、手动染色、灯格全灭及第 25 颗灯格单独发光。参见[灯面取样](../Documentation~/Lens.md)。
- `HoLiveGlareChecks` 检查相机与灯组绑定、重复筛选、手动染色、显式熄灭、分层、重开场景的初始读值和旧渲染包回退。参见[相机灯面星芒](../Documentation~/CameraGlare.md)。
- `HoStructureChecks` 检查直线、圆环、反向弧、双夹根部、音箱、灯架、话筒、后场道具、顶点与三角形、32 位索引及无效参数。
- `HoPropChecks` 检查 15 个道具和 6 套组合的嵌套连接、LOD、离地间距、灯夹安装、推车装载和立麦握点。再用 KitLighting.json 联动三套灯组，检查 14 个地址和跳帧复现。
- `HoLiveControlChecks` 读取包内原始 JSON，检查非法输入、空分组、清单顺序、停用设备、按地址覆盖、重名与跨组冲突回滚、切回手动分组、绝对帧重放、跟随目标销毁、观众动作与资源释放。禁用单灯时，灯面、场景光和体积光应一起熄灭。临时素材库会主动卸载图案并缩短数组，预期该组输出一次警告，观众继续采样，合法图案恢复后重新点亮。由 Sway 切至 Jump 时检查上一姿势和座位波形，倒序定位时两者应重置。图像差值比较在同一次运行同一设备内进行。

- `HoLiveControlChecks` 检查近席、远席网格切换和缺省回退，核对持棒侧、席位、颜色随机值、重复设置和旧网格回收。
- `HoLiveOutputChecks` 验证独立显示相机、上下黑边、外部输出、画幅变化、临时 Volume 归还与逐灯图集的角度和容量限制。
- `HoLiveControlChecks` 还会通过 HoStageScreen 和 HoUrpExtension 订阅同一台相机，检查画面共享、切镜保帧、清屏和最后一个订阅释放后的资源回收。
- `HoLiveControlChecks.RunHold` 需要真实的编辑器帧，命令中省略 `-quit`，由脚本退出。两台相机分别渲染动作切换、停止采样、持续暂停、恢复和硬切。检查每次绘制的动作与波形参数、时钟、网格及其他材质块属性，结果写入 `Review/AudienceHold/controls.tsv`。

输出在宿主 `Review` 子目录。图像用于检查轮廓、镜片和灯架，测试场景由脚本创建，不保存场景或角色资源。

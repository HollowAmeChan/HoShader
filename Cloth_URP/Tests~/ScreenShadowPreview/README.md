# Cloth 普通透明屏幕阴影

在独立的 Linear Unity 6000.3.15f1 工程中安装当前 Cloth_URP、启用屏幕阴影 ABI 1 的 HoURP 和 Extensions。把 `ClothTransparentScreenShadowSmoke.cs` 放入 `Assets/Editor`，使用新的输出目录运行。

```powershell
$env:HO_CLOTH_TRANSPARENT_OUTPUT = 'D:/Temp/HoClothTransparentShadow/d3d11'
New-Item -ItemType Directory -Path $env:HO_CLOTH_TRANSPARENT_OUTPUT | Out-Null
unity run $project --editor-version 6000.3.15f1 --timeout 240 --no-tail --no-accelerator `
  --log-file "$env:HO_CLOTH_TRANSPARENT_OUTPUT/unity.log" -- `
  -force-d3d11 --burst-disable-compilation -executeMethod ClothTransparentScreenShadowSmoke.Run
```

夹具使用单采样 Forward+ 正交相机和原生硬方向光。队列 2000 与 2450 的两个 Cloth 层、队列 3000 的 Cloth 层以及有效 alpha 为 0 的遮罩层重叠。早、晚阶段复用一个 owner，按深度各自匹配。回归覆盖零覆盖排除、缺失候选、无组材质接收、相同深度的登记 owner 与无组接收面隔离、停用早阶段、关闭阴影后的整帧合成对照，以及 OIT、队列切换、深度写入和 stencil 的资格。D3D 编译检查核对不透明、裁切、早晚透明和 OIT 片元的屏幕结果绑定。

通过时日志包含 `HO_CLOTH_TRANSPARENT_SCREEN_SHADOW_OK`。`report.json` 记录取样值与逐像素 RGB 差值，输出目录包含各次相机提交的线性 EXR。

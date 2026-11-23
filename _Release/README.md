# HoShader Release / 发布

## 中文

双击 `Build-UPM.bat`，脚本会读取 `Gem_BIRP/package.json` 的包名和版本，并在当前目录生成：

```text
com.hoshader.gem-birp-<version>.tgz
```

在 Unity Package Manager 中选择 **Add package from tarball**，然后选择生成的 `.tgz` 文件即可安装。

脚本使用 Windows 自带的 `tar.exe`，不会修改包内容，也不会把 `_Release`、Git 或临时构建目录打进包内。

`.tgz` 是 UPM 包的发布格式；`.unitypackage` 是传统的 `Assets/` 导入格式，不适合这个包含 `package.json`、`Editor/`、`Runtime/` 和 `Samples~` 的包。

构建 URP 特效包使用 `Build-Effect-URP-UPM.bat`，会按 `Effect_URP/package.json` 生成 `com.hoshader.effect-urp-<version>.tgz`。当前版本为 `com.hoshader.effect-urp-0.2.0.tgz`，包含图层 MatCap 独立公转 / 自转及保留 HDR 强度的标准阴影柔光。在 Package Manager 里选择 **Add package from tarball** 即可安装。

## English

Run `Build-UPM.bat`. It reads the package name and version from `Gem_BIRP/package.json` and writes this file next to the script:

```text
com.hoshader.gem-birp-<version>.tgz
```

In Unity Package Manager, choose **Add package from tarball** and select the generated `.tgz` file.

The script uses the Windows `tar.exe` tool, does not modify package contents, and excludes `_Release`, Git, and temporary build directories. Use `Build-Effect-URP-UPM.bat` to package `Effect_URP` as `com.hoshader.effect-urp-<version>.tgz`.

`.tgz` is the native UPM distribution format. `.unitypackage` is the legacy `Assets/` import format and is not appropriate for a package containing `package.json`, `Editor/`, `Runtime/`, and `Samples~`.

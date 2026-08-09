@echo off
setlocal EnableExtensions EnableDelayedExpansion

rem Build a Unity Package Manager tarball for Gem_BIRP.
rem The script uses the Windows tar.exe shipped with current Windows versions.

set "SCRIPT_DIR=%~dp0"
for %%I in ("%SCRIPT_DIR%..") do set "ROOT_DIR=%%~fI"
set "PACKAGE_DIR=%ROOT_DIR%\Gem_BIRP"
set "RELEASE_DIR=%SCRIPT_DIR%"

if not exist "%PACKAGE_DIR%\package.json" (
    echo [ERROR] Gem_BIRP/package.json was not found.
    exit /b 1
)

for /f "usebackq delims=" %%V in (`powershell.exe -NoProfile -ExecutionPolicy Bypass -Command "$manifest = ConvertFrom-Json -InputObject ([IO.File]::ReadAllText('%PACKAGE_DIR%\package.json')); $manifest.version"`) do set "VERSION=%%V"
for /f "usebackq delims=" %%N in (`powershell.exe -NoProfile -ExecutionPolicy Bypass -Command "$manifest = ConvertFrom-Json -InputObject ([IO.File]::ReadAllText('%PACKAGE_DIR%\package.json')); $manifest.name"`) do set "PACKAGE_NAME=%%N"

if not defined VERSION (
    echo [ERROR] Could not read package version.
    exit /b 1
)
if not defined PACKAGE_NAME (
    echo [ERROR] Could not read package name.
    exit /b 1
)

where tar.exe >nul 2>nul
if errorlevel 1 (
    echo [ERROR] tar.exe was not found. Use Windows 10 or newer, or install a compatible tar tool.
    exit /b 1
)

set "OUTPUT=%RELEASE_DIR%%PACKAGE_NAME%-%VERSION%.tgz"
set "STAGE=%TEMP%\HoShader-UPM-%RANDOM%-%RANDOM%"

if exist "%OUTPUT%" del /q "%OUTPUT%"
mkdir "%STAGE%\package" >nul 2>nul
if errorlevel 1 (
    echo [ERROR] Could not create the temporary staging directory.
    exit /b 1
)

rem Keep package metadata and .meta files, but exclude repository/build leftovers.
robocopy "%PACKAGE_DIR%" "%STAGE%\package" /E /COPY:DAT /DCOPY:DAT /R:1 /W:1 /NFL /NDL /NJH /NJS /XD ".git" "Library" "Temp" "obj" >nul
if errorlevel 8 (
    echo [ERROR] Failed to stage package files.
    rmdir /s /q "%STAGE%" >nul 2>nul
    exit /b 1
)

rem The package/ prefix matches the tarball layout produced by npm pack and UPM Pack.
tar.exe -a -c -f "%OUTPUT%" -C "%STAGE%" package
if errorlevel 1 (
    echo [ERROR] Failed to create the UPM tarball.
    rmdir /s /q "%STAGE%" >nul 2>nul
    exit /b 1
)

tar.exe -tzf "%OUTPUT%" | findstr /i "package/package.json" >nul
if errorlevel 1 (
    echo [ERROR] The tarball does not contain package/package.json.
    del /q "%OUTPUT%" >nul 2>nul
    rmdir /s /q "%STAGE%" >nul 2>nul
    exit /b 1
)

rmdir /s /q "%STAGE%" >nul 2>nul
echo [OK] Created "%OUTPUT%"
echo       Install it from Unity Package Manager with Add package from tarball.
exit /b 0

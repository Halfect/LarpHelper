@echo off
setlocal
cd /d "%~dp0"
title Build LarpHelper

set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" (
    echo C# compiler not found:
    echo %CSC%
    echo.
    echo Please install or repair 64-bit .NET Framework 4.8 on Windows 10/11.
    pause
    exit /b 1
)

if not exist "LarpHelper.cs" (
    echo LarpHelper.cs is missing.
    pause
    exit /b 1
)
if not exist "LarpHelper.ico" (
    if not exist "LarpHelper.ico.b64" (
        echo LarpHelper.ico.b64 is missing.
        pause
        exit /b 1
    )
    echo Decoding application icon...
    certutil.exe -decode "LarpHelper.ico.b64" "LarpHelper.ico" >nul
    if errorlevel 1 (
        echo Failed to decode LarpHelper.ico.
        pause
        exit /b 1
    )
)
if not exist "app.manifest" (
    echo app.manifest is missing.
    pause
    exit /b 1
)

echo Building LarpHelper.exe...
"%CSC%" /nologo /utf8output /langversion:5 /target:winexe /platform:x64 /optimize+ /win32icon:"LarpHelper.ico" /win32manifest:"app.manifest" /out:"LarpHelper.exe" /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Management.dll /reference:System.Web.Extensions.dll /reference:System.Windows.Forms.dll "LarpHelper.cs"

if errorlevel 1 (
    echo.
    echo BUILD FAILED. Review the compiler errors above.
    pause
    exit /b 1
)

echo.
echo BUILD SUCCEEDED: %CD%\LarpHelper.exe
echo.
echo Players only need LarpHelper.exe beside the Larp and game folders.
echo Source files, this build script, the ICO and the manifest are not needed by players.
pause
exit /b 0

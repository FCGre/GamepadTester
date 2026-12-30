@echo off
setlocal
set CSC=C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist "%CSC%" (
    echo Error: csc.exe not found at %CSC%
    exit /b 1
)

if not exist dist mkdir dist

if not exist dist\fonts_gz mkdir dist\fonts_gz

set PS32=C:\Windows\SysWOW64\WindowsPowerShell\v1.0\powershell.exe
if not exist "%PS32%" set PS32=powershell.exe

"%PS32%" -NoProfile -ExecutionPolicy Bypass -Command "[xml]$p = Get-Content '%~dp0GamepadTesterOffline.csproj'; $ns = New-Object System.Xml.XmlNamespaceManager($p.NameTable); $ns.AddNamespace('m','http://schemas.microsoft.com/developer/msbuild/2003'); $lines = @(); foreach ($n in $p.SelectNodes('//m:Compile/@Include', $ns)) { $lines += $n.Value }; foreach ($r in $p.SelectNodes('//m:EmbeddedResource', $ns)) { $inc = $r.GetAttribute('Include'); $ln = $r.SelectSingleNode('m:LogicalName', $ns).InnerText; if ($inc -like '*.ttf') { $src = Join-Path '%~dp0' $inc; $gzName = [System.IO.Path]::GetFileName($inc) + '.gz'; $dstRel = 'dist\fonts_gz\' + $gzName; $dst = Join-Path '%~dp0' $dstRel; if (-not (Test-Path $dst) -or (Get-Item $src).LastWriteTimeUtc -gt (Get-Item $dst).LastWriteTimeUtc) { $bytes = [System.IO.File]::ReadAllBytes($src); $fs = [System.IO.File]::Create($dst); $gz = New-Object System.IO.Compression.GZipStream($fs, [System.IO.Compression.CompressionMode]::Compress); try { $gz.Write($bytes, 0, $bytes.Length) } finally { $gz.Dispose(); $fs.Dispose() } }; $lines += ('/resource:' + $dstRel + ',' + $ln) } else { $lines += ('/resource:' + $inc + ',' + $ln) } }; [System.IO.File]::WriteAllLines('%~dp0dist\sources.rsp', $lines)"
if %errorlevel% neq 0 (
    echo Error generating source list from GamepadTesterOffline.csproj
    exit /b %errorlevel%
)

if /i "%MSBUILD_BUILD%"=="1" (
    for /f "delims=" %%M in ('where msbuild 2^>nul') do set MSBUILD_EXE=%%M
    if defined MSBUILD_EXE (
        echo Building via MSBuild: %MSBUILD_EXE%
        msbuild "%~dp0GamepadTesterOffline.csproj" /t:Build /p:Configuration=Release /p:Platform=x86 /nologo /v:minimal
        if %errorlevel% neq 0 (
            echo Build FAILED!
            exit /b %errorlevel%
        )
        copy /y App.config dist\GamepadTester.exe.config >nul
        copy /y lib\WebView2\Microsoft.Web.WebView2.Core.dll dist\ >nul
        copy /y lib\WebView2\Microsoft.Web.WebView2.WinForms.dll dist\ >nul
        copy /y lib\WebView2\WebView2Loader.dll dist\ >nul
        xcopy /e /i /y /q Assets3D dist\Assets3D >nul
        echo Build SUCCEEDED via MSBuild: dist\GamepadTester.exe
        exit /b 0
    )
)

set OPT_FLAGS=/optimize+ /filealign:512 /define:TRACE
if /i "%~1"=="debug" (
    set OPT_FLAGS=/debug:full /define:DEBUG;TRACE
    echo Building DEBUG configuration with PDB symbols...
)

"%CSC%" /nologo /target:winexe /platform:x86 %OPT_FLAGS% /warn:4 ^
    /win32manifest:app.manifest ^
    /win32icon:Assets\app.ico ^
    /out:dist\GamepadTester.exe ^
    /r:System.dll ^
    /r:System.Drawing.dll ^
    /r:System.Windows.Forms.dll ^
    /r:lib\WebView2\Microsoft.Web.WebView2.Core.dll ^
    /r:lib\WebView2\Microsoft.Web.WebView2.WinForms.dll ^
    @dist\sources.rsp

if %errorlevel% neq 0 (
    echo Build FAILED!
    exit /b %errorlevel%
)

copy /y App.config dist\GamepadTester.exe.config >nul
copy /y lib\WebView2\Microsoft.Web.WebView2.Core.dll dist\ >nul
copy /y lib\WebView2\Microsoft.Web.WebView2.WinForms.dll dist\ >nul
copy /y lib\WebView2\WebView2Loader.dll dist\ >nul
xcopy /e /i /y /q Assets3D dist\Assets3D >nul
echo Build SUCCEEDED: dist\GamepadTester.exe (.NET Framework 4.5)

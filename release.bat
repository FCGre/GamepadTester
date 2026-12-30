@echo off
setlocal
call "%~dp0build.bat"
if %errorlevel% neq 0 (
    echo Release FAILED during build!
    exit /b %errorlevel%
)

set PS32=C:\Windows\SysWOW64\WindowsPowerShell\v1.0\powershell.exe
if not exist "%PS32%" set PS32=powershell.exe

echo Running 32-bit offline test suite...
"%PS32%" -NoProfile -ExecutionPolicy Bypass -File "%~dp0tests\RunTests.ps1"
if %errorlevel% neq 0 (
    echo Release FAILED during automated tests!
    exit /b %errorlevel%
)

"%PS32%" -NoProfile -ExecutionPolicy Bypass -Command "Add-Type -AssemblyName System.IO.Compression; Add-Type -AssemblyName System.IO.Compression.FileSystem; $root = '%~dp0'.TrimEnd('\'); $ai = [System.IO.File]::ReadAllText((Join-Path $root 'Properties\AssemblyInfo.cs')); $m = [regex]::Match($ai, 'AssemblyVersion\(.([0-9]+\.[0-9]+\.[0-9]+)'); $ver = if ($m.Success) { $m.Groups[1].Value } else { '2.5.0' }; $zip = Join-Path $root ('dist\GamepadTesterOffline-v' + $ver + '-x86.zip'); $shaOut = Join-Path $root ('dist\GamepadTesterOffline-v' + $ver + '-x86.sha256'); if (Test-Path $zip) { [System.IO.File]::Delete($zip) }; $arch = [System.IO.Compression.ZipFile]::Open($zip, [System.IO.Compression.ZipArchiveMode]::Create); try { foreach ($f in @('dist\GamepadTester.exe','dist\GamepadTester.exe.config','dist\Microsoft.Web.WebView2.Core.dll','dist\Microsoft.Web.WebView2.WinForms.dll','dist\WebView2Loader.dll','README.md')) { $fp = Join-Path $root $f; [void][System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($arch, $fp, [System.IO.Path]::GetFileName($fp), [System.IO.Compression.CompressionLevel]::Optimal) }; $a3d = Join-Path $root 'dist\Assets3D'; foreach ($af in (Get-ChildItem -Path $a3d -Recurse -File)) { $rel = 'Assets3D/' + $af.FullName.Substring($a3d.Length + 1).Replace('\', '/'); [void][System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($arch, $af.FullName, $rel, [System.IO.Compression.CompressionLevel]::Optimal) } } finally { $arch.Dispose() }; $sha = [System.Security.Cryptography.SHA256]::Create(); try { $lines = foreach ($t in @((Join-Path $root 'dist\GamepadTester.exe'), $zip)) { $b = [System.IO.File]::ReadAllBytes($t); $h = ([BitConverter]::ToString($sha.ComputeHash($b))).Replace('-','').ToLowerInvariant(); ($h + '  ' + [System.IO.Path]::GetFileName($t)) }; [System.IO.File]::WriteAllLines($shaOut, $lines, [System.Text.UTF8Encoding]::new($false)) } finally { $sha.Dispose() }; Write-Output ('Release READY: ' + (Join-Path $root 'dist\GamepadTester.exe')); Write-Output ('Release ZIP  : ' + $zip); Write-Output ('SHA-256      : ' + $shaOut)"
if %errorlevel% neq 0 (
    echo Release FAILED during ZIP packaging!
    exit /b %errorlevel%
)

exit /b 0

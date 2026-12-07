# 스까런처 빌드: SkkaLauncher.exe (settings-template.ini, 빌드는 고른 폴더의 것, F4 치트(menyoo) 포함).
param([string]$Out = $PSScriptRoot)
$ErrorActionPreference = 'Stop'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$icon = 'D:\AI\mixfox-radeon-wt\apps\darner\darner.ico'
$exe = Join-Path $Out 'SkkaLauncher.exe'
$template = Join-Path $PSScriptRoot 'settings-template.ini'
$menyoo = Join-Path $PSScriptRoot 'menyoo.zip'
$dll = Join-Path $PSScriptRoot 'dualsense\xinput1_4.dll'
& $csc -nologo -target:winexe -platform:x64 -optimize+ -codepage:65001 "-out:$exe" "-win32icon:$icon" `
    "-resource:$template,settings-template.ini" `
    "-resource:$menyoo,menyoo.zip" "-resource:$dll,xinput1_4.dll" `
    -r:System.dll -r:System.Drawing.dll -r:System.Windows.Forms.dll -r:System.IO.Compression.dll -r:System.IO.Compression.FileSystem.dll -r:Microsoft.VisualBasic.dll `
    (Join-Path $PSScriptRoot 'CnfLauncher.cs') (Join-Path $PSScriptRoot 'Ko.cs')
if ($LASTEXITCODE -ne 0) { throw 'build failed' }
Get-Item $exe | Select-Object Name, Length

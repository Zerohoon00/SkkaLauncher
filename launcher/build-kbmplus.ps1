# SkkaLauncher + KBM-Plus (2026.12.08.01 기반) 빌드 스크립트
# 사용법: launcher 폴더에 기존 SkkaLauncher의 menyoo.zip, xinput1_4.dll, app.ico와
#         larp-kbm-plus에서 빌드한 kbm-plus.dll을 두고 실행하세요.
param([string]$Out = $PSScriptRoot)
$ErrorActionPreference = 'Stop'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$exe = Join-Path $Out 'SkkaLauncher.exe'

$argsList = @(
    '-nologo', '-target:winexe', '-platform:x64', '-optimize+', '-codepage:65001',
    "-out:$exe",
    "-resource:$(Join-Path $PSScriptRoot 'settings-template.ini'),settings-template.ini",
    "-resource:$(Join-Path $PSScriptRoot 'menyoo.zip'),menyoo.zip",
    "-resource:$(Join-Path $PSScriptRoot 'xinput1_4.dll'),xinput1_4.dll",
    "-resource:$(Join-Path $PSScriptRoot 'kbm-plus.dll'),kbm-plus.dll",
    "-resource:$(Join-Path $PSScriptRoot 'controls-mode1.ini'),controls-mode1.ini",
    "-resource:$(Join-Path $PSScriptRoot 'controls-mode2.ini'),controls-mode2.ini",
    '-r:System.dll', '-r:System.Drawing.dll', '-r:System.Windows.Forms.dll',
    '-r:System.IO.Compression.dll', '-r:System.IO.Compression.FileSystem.dll', '-r:Microsoft.VisualBasic.dll'
)
$ico = Join-Path $PSScriptRoot 'app.ico'
if (Test-Path $ico) { $argsList += "-win32icon:$ico" }
$argsList += (Join-Path $PSScriptRoot 'CnfLauncher.cs')
$argsList += (Join-Path $PSScriptRoot 'Ko.cs')

& $csc @argsList
if ($LASTEXITCODE -ne 0) { throw 'build failed' }
Get-Item $exe | Select-Object Name, Length

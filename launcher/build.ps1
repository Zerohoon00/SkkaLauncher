# 스까런처 빌드: SkkaLauncher.exe (DelusionFix 1.3.4 한글/F4판 + 순정 CNF 호환, 실행 시 덮어쓰기 방지).
param([string]$Out = $PSScriptRoot)
$ErrorActionPreference = 'Stop'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$assets = Join-Path $PSScriptRoot 'assets'
$icon = Join-Path $assets 'darner.ico'
$exe = Join-Path $Out 'SkkaLauncher.exe'
$template = Join-Path $PSScriptRoot 'settings-template.ini'
$larp = Join-Path $assets 'larp.exe'
$sdl = Join-Path $assets 'SDL3.dll'
$runtime = Join-Path $assets 'cnf-runtime.zip'
$bindings = Join-Path $assets 'bindings.ini'
$controls = Join-Path $assets 'controls.example.ini'
$options = Join-Path $assets 'options.ini'
$buildTxt = Join-Path $assets 'BUILD.txt'
$lists = Join-Path $assets 'trainer-lists.txt'
$sites = Join-Path $assets 'trainer-sites.txt'

foreach ($req in @($csc, $icon, $template, $larp, $sdl, $runtime, $bindings, $controls, $options, $buildTxt, $lists, $sites)) {
    if (-not (Test-Path -LiteralPath $req)) { throw "missing build asset: $req" }
}

& $csc -nologo -target:winexe -platform:x64 -optimize+ -codepage:65001 "-out:$exe" "-win32icon:$icon" `
    "-resource:$template,settings-template.ini" `
    "-resource:$larp,larp.exe" `
    "-resource:$sdl,SDL3.dll" `
    "-resource:$runtime,cnf-runtime.zip" `
    "-resource:$bindings,bindings.ini" `
    "-resource:$controls,controls.example.ini" `
    "-resource:$options,options.ini" `
    "-resource:$buildTxt,BUILD.txt" `
    "-resource:$lists,trainer-lists.txt" `
    "-resource:$sites,trainer-sites.txt" `
    -r:System.dll -r:System.Drawing.dll -r:System.Windows.Forms.dll -r:System.IO.Compression.dll -r:System.IO.Compression.FileSystem.dll `
    (Join-Path $PSScriptRoot 'CnfLauncher.cs') (Join-Path $PSScriptRoot 'Ko.cs')
if ($LASTEXITCODE -ne 0) { throw 'build failed' }
Get-Item $exe | Select-Object Name, Length

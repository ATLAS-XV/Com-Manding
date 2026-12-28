# Builds Com-Manding with the compiler that ships with Windows. ASCII only: PowerShell 5.1 reads this file as ANSI.
#   -Setup  also builds the installer, Com-Manding-Setup.exe      -To <folder>  puts them there instead
#   -Tests <folder>  also builds the tests there                   -NoApp  tests only
param([string]$Tests, [string]$To, [switch]$NoApp, [switch]$Setup)
$ErrorActionPreference = 'Stop'
$src = $PSScriptRoot
$net = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$csc = "$net\csc.exe"
$common = '/nologo', '/optimize+', '/platform:x64', '/codepage:65001', '/utf8output', '/warn:4', '/highentropyva+'
$json = "/reference:$net\System.Web.Extensions.dll"
$wpf = ('PresentationCore', 'PresentationFramework', 'WindowsBase' | ForEach-Object { "/reference:$net\WPF\$_.dll" }) + "/reference:$net\System.Xaml.dll"
$lib = 'Core.cs', 'Net.cs', 'Fleet.cs', 'Shortcut.cs' | ForEach-Object { Join-Path $src $_ }
$ico = Join-Path $src 'app.ico'   # drawn by make-icon.ps1
$look = "/win32icon:$ico", "/win32manifest:$src\app.manifest", "/resource:$src\Window.xaml,Window.xaml", "/resource:$ico,app.ico"

if (-not $NoApp) {
    $out = Join-Path $(if ($To) { $To } else { Split-Path $src }) 'Com-Manding.exe'
    $app = 'About.cs', 'App.cs', 'Rights.cs', 'Shell.cs', 'Look.cs' | ForEach-Object { Join-Path $src $_ }
    & $csc $common /target:winexe "/out:$out" $wpf $json $look "/resource:$src\apps.json,apps.json" $lib $app
    if ($LASTEXITCODE) { throw 'app build failed' }
    "built Com-Manding.exe: $([math]::Round((Get-Item -LiteralPath $out).Length / 1KB)) KB"
    if ($Setup) {
        $sout = Join-Path (Split-Path $out) 'Com-Manding-Setup.exe'
        $parts = 'About.cs', 'Setup.cs', 'Install.cs', 'Rights.cs', 'Look.cs' | ForEach-Object { Join-Path $src $_ }
        & $csc $common /target:winexe "/out:$sout" $wpf $json $look "/resource:$out,Com-Manding.exe" "/resource:$(Join-Path (Split-Path $src) 'LICENSE'),LICENSE" "/resource:$src\home.txt,home.txt" "/resource:$src\Setup.xaml,Setup.xaml" $lib $parts
        if ($LASTEXITCODE) { throw 'installer build failed' }
        "built Com-Manding-Setup.exe: $([math]::Round((Get-Item -LiteralPath $sout).Length / 1KB)) KB"
    }
}
if ($Tests) {
    New-Item -ItemType Directory -Force $Tests | Out-Null
    & $csc $common /target:winexe "/out:$(Join-Path $Tests 'Fake.exe')" (Join-Path $src 'tests\Fake.cs')
    if ($LASTEXITCODE) { throw 'fake build failed' }
    & $csc $common /target:exe "/out:$(Join-Path $Tests 'Tests.exe')" $json "/resource:$src\apps.json,apps.json" $lib (Join-Path $src 'Install.cs') (Join-Path $src 'tests\Tests.cs')
    if ($LASTEXITCODE) { throw 'tests build failed' }
    'built tests'
}

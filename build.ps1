param([switch]$Test)
$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
$kits = (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows Kits\Installed Roots').KitsRoot10
$metadata = Get-ChildItem (Join-Path $kits 'UnionMetadata') -Directory |
    Where-Object { $_.Name -match '^10\.0\.\d+\.\d+$' -and [version]$_.Name -ge [version]'10.0.17763.0' } |
    Sort-Object { [version]$_.Name } -Descending |
    ForEach-Object { Join-Path $_.FullName 'Windows.winmd' } |
    Where-Object { Test-Path $_ } | Select-Object -First 1

if (!$metadata) { throw 'Install Windows SDK 10.0.17763.0 or newer.' }
if (!(Test-Path $compiler)) { throw 'Install .NET Framework 4.8 on 64-bit Windows.' }

$references = @("/reference:$metadata", '/reference:System.Xaml.dll')
foreach ($library in @('System.Runtime', 'System.Runtime.WindowsRuntime',
    'System.Runtime.InteropServices.WindowsRuntime', 'WPF\WindowsBase',
    'WPF\PresentationFramework', 'WPF\PresentationCore')) {
    $references += "/reference:$framework\$library.dll"
}
$bin = Join-Path $PSScriptRoot 'bin'
New-Item -ItemType Directory -Force $bin | Out-Null
$sources = (Get-ChildItem (Join-Path $PSScriptRoot 'src') -Filter '*.cs').FullName
& $compiler /nologo /target:winexe /optimize+ "/out:$bin\Ripple.exe" @references @sources
if ($LASTEXITCODE) { throw 'Ripple build failed.' }
Write-Host "Built $bin\Ripple.exe"

if ($Test) {
    & $compiler /nologo /target:exe /main:Ripple.PreviewTest "/out:$bin\PreviewTest.exe" @references @sources "$PSScriptRoot\tests\PreviewTest.cs"
    if ($LASTEXITCODE) { throw 'Test build failed.' }
    & "$bin\PreviewTest.exe"
    if ($LASTEXITCODE) { throw 'Preview test failed.' }
}

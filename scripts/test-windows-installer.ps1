# Run only on a clean Windows CI machine. Tests the real release installer, not a sandbox variant.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$installer = Join-Path $root 'bin\RippleSetup.exe'
$expected = (Get-FileHash (Join-Path $root 'bin\Ripple.exe') -Algorithm SHA256).Hash
$testBase = Join-Path $env:RUNNER_TEMP ('RippleRelease-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force $testBase | Out-Null
if (Test-Path (Join-Path $env:LOCALAPPDATA 'Ripple')) { throw 'Expected a clean CI profile' }

Add-Type @'
using System;
using System.Runtime.InteropServices;
using System.Text;
public static class RippleWindowCheck {
    private delegate bool EnumProc(IntPtr hwnd, IntPtr param);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc fn, IntPtr value);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] private static extern int GetWindowText(IntPtr hwnd, StringBuilder title, int max);
    public static bool HasVisibleWidget(int processId) {
        bool found = false;
        EnumWindows((hwnd, param) => {
            uint pid; GetWindowThreadProcessId(hwnd, out pid);
            if (pid != processId || !IsWindowVisible(hwnd)) return true;
            var title = new StringBuilder(128);
            GetWindowText(hwnd, title, title.Capacity);
            if (title.ToString() == "Ripple") found = true;
            return !found;
        }, IntPtr.Zero);
        return found;
    }
}
'@

function Install-Ripple([string]$setup, [string]$destination, [string]$label) {
    $log = Join-Path $testBase "$label.log"
    $arguments = "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP- /MERGETASKS=!startup /DIR=`"$destination`" /LOG=`"$log`""
    $process = Start-Process -FilePath $setup -ArgumentList $arguments -PassThru -Wait
    if ($process.ExitCode -ne 0) { Get-Content $log -Tail 30; throw "$label failed: $($process.ExitCode)" }
    if (!(Test-Path (Join-Path $destination 'Ripple.exe'))) { throw "$label missing Ripple.exe" }
    Write-Host "$label passed"
}
function Assert-Latest([string]$destination) {
    $exe = Join-Path $destination 'Ripple.exe'
    if ((Get-FileHash $exe -Algorithm SHA256).Hash -ne $expected) { throw 'Installed executable hash differs from build' }
    if ((Get-Item $exe).VersionInfo.FileVersion -ne '1.2.0.0') { throw 'Wrong installed executable version' }
}
function Smoke-Ripple([string]$destination) {
    $process = Start-Process -FilePath (Join-Path $destination 'Ripple.exe') -PassThru
    try {
        $visible = $false
        for ($i = 0; $i -lt 20; $i++) {
            Start-Sleep -Milliseconds 500
            $process.Refresh()
            if ($process.HasExited) { throw "Ripple exited unexpectedly: $($process.ExitCode)" }
            if ([RippleWindowCheck]::HasVisibleWidget($process.Id)) { $visible = $true; break }
        }
        if (!$visible) { throw 'No visible widget window detected' }
        Write-Host 'Installed Ripple launched and displayed its widget'
    } finally {
        if (!$process.HasExited) { Stop-Process -Id $process.Id -Force; $process.WaitForExit(5000) | Out-Null }
    }
}
function Uninstall-Ripple([string]$destination) {
    $uninstaller = Get-ChildItem $destination -Filter 'unins*.exe' | Select-Object -First 1
    if (!$uninstaller) { throw 'Uninstaller is missing' }
    $process = Start-Process -FilePath $uninstaller.FullName -ArgumentList '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART' -PassThru -Wait
    if ($process.ExitCode -ne 0 -or (Test-Path (Join-Path $destination 'Ripple.exe'))) { throw 'Uninstall failed' }
    Write-Host 'Uninstall passed'
}

$fresh = Join-Path $testBase 'fresh'
Install-Ripple $installer $fresh 'Fresh install'
Assert-Latest $fresh
Smoke-Ripple $fresh
Uninstall-Ripple $fresh

$old = Join-Path $testBase 'RippleSetup-1.0.1.exe'
Invoke-WebRequest -Uri 'https://github.com/arist-pantel/Ripple/releases/download/v1.0.1/RippleSetup.exe' -OutFile $old
$upgrade = Join-Path $testBase 'upgrade'
Install-Ripple $old $upgrade 'Previous version install'
$profile = Join-Path $env:LOCALAPPDATA 'Ripple'
New-Item -ItemType Directory -Force $profile | Out-Null
$layout = Join-Path $profile 'layout.txt'
$studio = Join-Path $profile 'studio.xml'
Set-Content -Path $layout -Value @('10','10','1','False') -Encoding UTF8
Set-Content -Path $studio -Value '<StudioSettings><LowPower>true</LowPower></StudioSettings>' -Encoding UTF8
$beforeLayout = (Get-FileHash $layout).Hash
$beforeStudio = (Get-FileHash $studio).Hash
Install-Ripple $installer $upgrade 'Upgrade from v1.0.1'
Assert-Latest $upgrade
if ((Get-FileHash $layout).Hash -ne $beforeLayout -or (Get-FileHash $studio).Hash -ne $beforeStudio) {
    throw 'Upgrade overwrote user settings'
}
Smoke-Ripple $upgrade
Uninstall-Ripple $upgrade
Write-Host 'Installer fresh install, upgrade, settings preservation and launch tests passed.'

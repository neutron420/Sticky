[CmdletBinding()]
param(
    [string]$AppPath,
    [switch]$Uninstall
)
$ErrorActionPreference = 'Stop'
$startMenuShortcut = Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs\Sticky.lnk'
$uninstallKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\Sticky'
$appPathsKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\App Paths\Sticky.exe'

if ($Uninstall) {
    if (Test-Path -LiteralPath $startMenuShortcut) {
        Remove-Item -LiteralPath $startMenuShortcut -Force
    }
    if (Test-Path -LiteralPath $uninstallKey) {
        Remove-Item -LiteralPath $uninstallKey -Recurse -Force
    }
    if (Test-Path -LiteralPath $appPathsKey) {
        Remove-Item -LiteralPath $appPathsKey -Recurse -Force
    }
    try {
        Remove-ItemProperty -Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name 'Sticky' -ErrorAction SilentlyContinue
    } catch {}
    Write-Output 'Removed Sticky from Start Menu, Startup, and Windows Installed Apps. Your notes in %LOCALAPPDATA%\Sticky were kept.'
    return
}

if (!$AppPath) {
    $AppPath = Join-Path (Split-Path $PSScriptRoot) 'dist\Sticky\Sticky.exe'
}
$exe = (Resolve-Path -LiteralPath $AppPath).Path
$dir = Split-Path -Parent $exe
$version = (Get-Item -LiteralPath $exe).VersionInfo.FileVersion
if (!$version) { $version = '0.3.0.0' }
$displayVersion = ($version.Split('.')[0..2] -join '.')
$sizeKb = [int][Math]::Ceiling(((Get-ChildItem -LiteralPath $dir -Recurse -File | Measure-Object -Property Length -Sum).Sum) / 1KB)
$uninstallScript = (Resolve-Path -LiteralPath $PSCommandPath).Path

$shell = New-Object -ComObject WScript.Shell
$shortcut = $shell.CreateShortcut($startMenuShortcut)
$shortcut.TargetPath = $exe
$shortcut.WorkingDirectory = $dir
$shortcut.IconLocation = "$exe,0"
$shortcut.Description = 'Sticky — Quick edge-docked notes for Windows'
$shortcut.Save()

New-Item -Path $uninstallKey -Force | Out-Null
New-ItemProperty -Path $uninstallKey -Name DisplayName -Value 'Sticky' -PropertyType String -Force | Out-Null
New-ItemProperty -Path $uninstallKey -Name DisplayVersion -Value $displayVersion -PropertyType String -Force | Out-Null
New-ItemProperty -Path $uninstallKey -Name Publisher -Value 'Sticky' -PropertyType String -Force | Out-Null
New-ItemProperty -Path $uninstallKey -Name DisplayIcon -Value "$exe,0" -PropertyType String -Force | Out-Null
New-ItemProperty -Path $uninstallKey -Name InstallLocation -Value $dir -PropertyType String -Force | Out-Null
New-ItemProperty -Path $uninstallKey -Name InstallDate -Value (Get-Date -Format 'yyyyMMdd') -PropertyType String -Force | Out-Null
New-ItemProperty -Path $uninstallKey -Name EstimatedSize -Value $sizeKb -PropertyType DWord -Force | Out-Null
New-ItemProperty -Path $uninstallKey -Name NoModify -Value 1 -PropertyType DWord -Force | Out-Null
New-ItemProperty -Path $uninstallKey -Name NoRepair -Value 1 -PropertyType DWord -Force | Out-Null
New-ItemProperty -Path $uninstallKey -Name UninstallString -Value "powershell.exe -NoProfile -ExecutionPolicy Bypass -File `"$uninstallScript`" -Uninstall" -PropertyType String -Force | Out-Null

New-Item -Path $appPathsKey -Force | Out-Null
New-ItemProperty -Path $appPathsKey -Name '(Default)' -Value $exe -PropertyType String -Force | Out-Null
New-ItemProperty -Path $appPathsKey -Name Path -Value $dir -PropertyType String -Force | Out-Null

Write-Output "Registered Sticky $displayVersion ($exe) in Start Menu and Windows Installed Apps."

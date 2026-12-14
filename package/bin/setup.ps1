# PolarLVD first-time setup: pick your game folder, then set the NVIDIA shader heap (NVIDIA cards only).
$ErrorActionPreference = 'Stop'
$Host.UI.RawUI.WindowTitle = 'PolarLVD - Setup'
$bin = $PSScriptRoot
$root = Split-Path $bin -Parent
$exe = Join-Path $bin 'PolarLVD.exe'

Write-Host 'PolarLVD setup' -ForegroundColor Green
Write-Host ''
Write-Host 'Step 1/2: choose your unpacked game folder (the one that contains game_scarlett_master.exe).'
Add-Type -AssemblyName System.Windows.Forms
$dlg = New-Object System.Windows.Forms.FolderBrowserDialog
$dlg.Description = 'Choose your unpacked game folder (it contains game_scarlett_master.exe)'
$dlg.ShowNewFolderButton = $false
$game = $null
while (-not $game) {
    if ($dlg.ShowDialog() -ne [System.Windows.Forms.DialogResult]::OK) { Write-Host 'Setup cancelled.' -ForegroundColor Yellow; Read-Host 'Press Enter to close' | Out-Null; exit 1 }
    $candidate = Join-Path $dlg.SelectedPath 'game_scarlett_master.exe'
    if (Test-Path -LiteralPath $candidate) { $game = $dlg.SelectedPath }
    else { [System.Windows.Forms.MessageBox]::Show("game_scarlett_master.exe was not found in:`n$($dlg.SelectedPath)`n`nPick the folder that contains it.", 'PolarLVD') | Out-Null }
}
Set-Content -LiteralPath (Join-Path $root 'game-dir.txt') -Value $game -Encoding UTF8
Write-Host "Game folder saved: $game" -ForegroundColor Cyan

Write-Host ''
Write-Host 'Step 2/2: NVIDIA shader heap.'
$gpus = @(Get-CimInstance Win32_VideoController | Select-Object -ExpandProperty Name)
if (-not ($gpus -match 'NVIDIA')) {
    Write-Host 'No NVIDIA card found: nothing to do.' -ForegroundColor Cyan
} else {
    # VRAM in MB from the display driver's registry entry (Win32_VideoController caps at 4 GB).
    $vram = 0
    Get-ChildItem 'HKLM:\SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}' -ErrorAction SilentlyContinue | ForEach-Object {
        $p = Get-ItemProperty $_.PSPath -ErrorAction SilentlyContinue
        if ($p.DriverDesc -match 'NVIDIA' -and $p.'HardwareInformation.qwMemorySize') { $vram = [math]::Max($vram, [int64]$p.'HardwareInformation.qwMemorySize' / 1MB) }
    }
    $mb = if ($vram -ge 11000) { 2048 } else { 1024 }
    Write-Host "NVIDIA card with about $([math]::Round($vram / 1024)) GB: the shader heap is set to $mb MB."
    Write-Host 'Without it the game can crash right after loading (0x887A0005).'
    Write-Host 'Windows will ask for administrator rights: click Yes.' -ForegroundColor Yellow
    try {
        $p = Start-Process -FilePath $exe -ArgumentList @('nv-profile', '--mb', "$mb", '--exe', 'PolarLVD.exe') -Verb RunAs -Wait -PassThru
        if ($p.ExitCode -eq 0) { Write-Host 'NVIDIA shader heap set.' -ForegroundColor Cyan }
        else { Write-Host "nv-profile ended with code $($p.ExitCode). You can run Setup again later." -ForegroundColor Yellow }
    } catch {
        Write-Host 'Skipped (administrator rights refused). Run Setup again to set it.' -ForegroundColor Yellow
    }
}

Write-Host ''
Write-Host 'Done. Start the game with "PolarLVD Launcher.exe".' -ForegroundColor Green
Read-Host 'Press Enter to close' | Out-Null

# PolarLVD launcher. Everything stays inside the PolarLVD folder: saves in data\, shader cache in cache\,
# a copy of your saves in backups\ at every start and exit, logs in logs\.
#   -Fg60   60 FPS mode: 30 fps rendered + DLSS frame generation 2x (RTX 40 / 50 cards only)
#   -Check  print what would be started, start nothing
param([switch]$Fg60, [switch]$Check)
$ErrorActionPreference = 'Continue'
$Host.UI.RawUI.WindowTitle = 'PolarLVD'
$bin = $PSScriptRoot
$root = Split-Path $bin -Parent
$exe = Join-Path $bin 'PolarLVD.exe'

$gameFile = Join-Path $root 'game-dir.txt'
if (-not (Test-Path -LiteralPath $gameFile)) {
    Write-Host 'First start: running Setup.' -ForegroundColor Yellow
    & (Join-Path $bin 'setup.ps1')
    if (-not (Test-Path -LiteralPath $gameFile)) { exit 1 }
}
$gameDir = (Get-Content -LiteralPath $gameFile -Raw).Trim()
$game = Join-Path $gameDir 'game_scarlett_master.exe'
if (-not (Test-Path -LiteralPath $game)) {
    Write-Host "game_scarlett_master.exe not found in $gameDir. Pick it again in PolarLVD Launcher.exe (Browse)." -ForegroundColor Red
    Read-Host 'Press Enter to close' | Out-Null; exit 1
}
if (-not $Check -and (Get-Process PolarLVD -ErrorAction SilentlyContinue)) {
    Write-Host 'PolarLVD is already running.' -ForegroundColor Yellow; Start-Sleep 3; exit 0
}

$data = Join-Path $root 'data'; $cache = Join-Path $root 'cache'; $logs = Join-Path $root 'logs'; $backups = Join-Path $root 'backups'
foreach ($d in $data, $cache, $logs, $backups) { New-Item -ItemType Directory -Force $d | Out-Null }

# Save backup: every title's saves folder, dated; the 20 newest copies are kept.
function Backup-Saves([string]$tag) {
    $saves = Get-ChildItem $data -Directory -ErrorAction SilentlyContinue | ForEach-Object { Join-Path $_.FullName 'saves' } | Where-Object { Test-Path $_ }
    foreach ($s in $saves) {
        $title = Split-Path (Split-Path $s -Parent) -Leaf
        $dest = Join-Path $backups ("{0}-{1:yyyyMMdd-HHmmss}{2}" -f $title, (Get-Date), $tag)
        Copy-Item -Recurse -LiteralPath $s $dest -ErrorAction SilentlyContinue
    }
    Get-ChildItem $backups -Directory | Sort-Object CreationTime -Descending | Select-Object -Skip 20 | Remove-Item -Recurse -Force -ErrorAction SilentlyContinue
}

# VRAM (MB) of the biggest card, from the display driver's registry entry.
$vram = 0
Get-ChildItem 'HKLM:\SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}' -ErrorAction SilentlyContinue | ForEach-Object {
    $p = Get-ItemProperty $_.PSPath -ErrorAction SilentlyContinue
    if ($p.'HardwareInformation.qwMemorySize') { $vram = [math]::Max($vram, [int64]$p.'HardwareInformation.qwMemorySize' / 1MB) }
}
$nvidia = [bool](@(Get-CimInstance Win32_VideoController | Select-Object -ExpandProperty Name) -match 'NVIDIA')

$env:LARP_DATA_DIR = $data
$env:LARP_CACHE_DIR = $cache
$env:LARP_SHADER_REPLACE = Join-Path $bin 'shader-replace'
$env:LARP_DISPLAY_MODE = 'borderless'
$env:LARP_PRELOAD_THREADS = 'high'
$env:LARP_PERF_OVERLAY = '1'            # fps panel at start, F9 hides it
# Anti-freeze: a shader first met in play is skipped for a moment instead of freezing the game.
$env:LARP_PIPELINE_WAIT_MS = '8'
$env:LARP_PIPELINE_SKIP_UNTIL_MADE = '1'
$env:LARP_OPT_COPY_BATCH = '0'      # upstream copy-batch regression: 16-22 fps with it on our build
$env:LARP_RESOLUTION = '1080p'
if ($nvidia) { $env:LARP_UPSCALER = 'dlss'; $env:LARP_DLSS_PRESET = 'K'; $env:LARP_UPSCALER_SCALE = 'balanced'; $env:LARP_SHARPENING = '0.4' }
else { $env:LARP_UPSCALER = 'fsr'; $env:LARP_UPSCALER_SCALE = '0.77'; $env:LARP_SHARPENING = '0.5' }

$runArgs = @('run', $game)
if ($Fg60) {
    # Our tested setup (RTX 5060 8 GB): Series X, 30 fps rendered, DLSS frame generation 2x = ~60 shown.
    $env:LARP_FRAME_GENERATION = '2x'; $env:LARP_FRAME_GENERATOR = 'dlss'; $env:LARP_FRAME_RATE = '30'
    $runArgs += @('--console', 'series-x', '--stream-budget', '2800')
    $mode = '60 FPS (DLSS frame generation)'
} else {
    $console = if ($vram -ge 11000) { 'series-x' } else { 'series-s' }
    $runArgs += @('--console', $console)
    $mode = "standard ($console)"
}
$runArgs += '--execute'

$log = Join-Path $logs ("polarlvd-{0:yyyyMMdd-HHmmss}.log" -f (Get-Date))
if ($Check) {
    Write-Host "Mode: $mode, VRAM ~$vram MB, NVIDIA: $nvidia"
    Write-Host "$exe $($runArgs -join ' ')"
    Get-ChildItem env:LARP_* | Sort-Object Name | ForEach-Object { "  $($_.Name)=$($_.Value)" }
    exit 0
}

Write-Host "PolarLVD - $mode. Keep this window open: your saves are backed up when the game closes." -ForegroundColor Green
Write-Host 'In game: F10 settings, F9 fps panel, Alt+Enter fullscreen. The first session can show objects a moment late while shaders are prepared.' -ForegroundColor DarkGray
Backup-Saves '-start'
Push-Location $bin
try { & $exe @args 2>&1 | Tee-Object -FilePath $log | Out-Null }
finally { Pop-Location }
Backup-Saves '-exit'
Write-Host "Game closed. Saves backed up in $backups" -ForegroundColor DarkGray
Start-Sleep 3

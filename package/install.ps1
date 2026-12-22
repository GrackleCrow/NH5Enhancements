# NH5Enhancements_Heat5 - installer (H5 Core package). Run through install.bat.
# 2026-12-12: the mod no longer brings its own winhttp.dll / doorstop_config.ini / Harmony. H5 Core (folder "core") does that and
# starts every mod in <game>\Mods. This installer installs H5 Core when the game has none, then puts the mod's files in
# <game>\Mods\NH5Enhancements_Heat5\ (without a "core" folder H5 Core must already be installed). H5 Core copies them into the game at the next game start (log: H5TrackLoader\core\core.log).
param([string]$GamePath = "", [switch]$SkipRunningCheck)
$ErrorActionPreference = "Stop"
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$modName = "NH5Enhancements_Heat5"
$oldRecord = ""
function Find-Game {
    $cands = @()
    try {
        $steam = (Get-ItemProperty "HKCU:\Software\Valve\Steam" -ErrorAction Stop).SteamPath
        if ($steam) {
            $cands += (Join-Path $steam "steamapps\common\NASCAR Heat 5")
            $vdf = Join-Path $steam "steamapps\libraryfolders.vdf"
            if (Test-Path $vdf) {
                foreach ($m in [regex]::Matches((Get-Content $vdf -Raw), '"path"\s+"([^"]+)"')) {
                    $cands += (Join-Path ($m.Groups[1].Value -replace '\\\\', '\') "steamapps\common\NASCAR Heat 5")
                }
            }
        }
    } catch { }
    $cands += "C:\Program Files (x86)\Steam\steamapps\common\NASCAR Heat 5"
    foreach ($c in $cands) { if (Test-Path (Join-Path $c "NASCARHeat5.exe")) { return $c } }
    return $null
}
function Pick-Game([string]$given) {
    if ($given) { $p = $given }
    else {
        $found = Find-Game
        if ($found) {
            Write-Host "NASCAR Heat 5 found: $found"
            $ans = Read-Host "Press Enter to use it, or paste another NASCAR Heat 5 folder"
            $p = if ($ans -and $ans.Trim()) { $ans.Trim().Trim('"') } else { $found }
        } else { $p = (Read-Host "Paste the NASCAR Heat 5 folder (the one with NASCARHeat5.exe)").Trim().Trim('"') }
    }
    if (-not (Test-Path (Join-Path $p "NASCARHeat5.exe"))) { throw "NASCARHeat5.exe not found in '$p'" }
    return (Resolve-Path $p).Path
}

$GamePath = Pick-Game $GamePath
Write-Host "Game folder: $GamePath"
if (-not $SkipRunningCheck -and (Get-Process -Name NASCARHeat5 -ErrorAction SilentlyContinue)) { throw "NASCAR Heat 5 is running - close it first." }
$ld = Join-Path $GamePath "H5TrackLoader"

# installed earlier with the old installer (no H5 Core)? two copies of the same files would fight - run that package's old uninstall.bat first
if ($oldRecord -and (Test-Path (Join-Path $ld $oldRecord))) {
    throw "$modName is already installed with its OLD installer (H5TrackLoader\$oldRecord). Run the old uninstall.bat of that package first, then run this installer."
}

# H5 Core first, when the game has none
if (-not (Test-Path (Join-Path $ld "h5core_install.txt"))) {
    $coreInstall = Join-Path $here "core\install.ps1"
    if (Test-Path $coreInstall) {
        Write-Host "Installing H5 Core first ..."
        & $coreInstall -GamePath $GamePath -SkipRunningCheck
        if (-not (Test-Path (Join-Path $ld "h5core_install.txt"))) { throw "H5 Core did not install - see the messages above." }
    } elseif ((Test-Path (Join-Path $GamePath "winhttp.dll")) -and (Test-Path (Join-Path $ld "H5TrackLoader.dll"))) {
        Write-Host "H5 Core found (installed another way)."
    } else {
        throw "H5 Core is not installed in this game. Install it first (NASCAR Heat Modding Discord: https://discord.gg/nascar-heat-5-modding-1543811899009794070), then run install.bat again."
    }
}

# the mod
$dst = Join-Path $GamePath ("Mods\" + $modName)
if (Test-Path -LiteralPath $dst) { Remove-Item -LiteralPath $dst -Recurse -Force }
New-Item -ItemType Directory -Force -Path $dst | Out-Null
Copy-Item -Path (Join-Path $here "files\*") -Destination $dst -Recurse -Force
Write-Host ""
Write-Host "$modName is in $dst" -ForegroundColor Green
Write-Host "Start NASCAR Heat 5: H5 Core puts the mod in place at the start (the first start can take a little longer)."
Write-Host "What happened: H5TrackLoader\core\core.log. Switch the mod off: put _ in front of its folder name in Mods."

# NH5Enhancements_Heat5 - uninstaller (H5 Core package). Run through uninstall.bat.
# Deletes <game>\Mods\NH5Enhancements_Heat5 . H5 Core takes the mod's files out of the game at the next game start and puts back any
# game file the mod had replaced. H5 Core itself stays (its own uninstall.bat is in the "core" folder).
param([string]$GamePath = "", [switch]$SkipRunningCheck)
$ErrorActionPreference = "Stop"
$modName = "NH5Enhancements_Heat5"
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
if (-not $SkipRunningCheck -and (Get-Process -Name NASCARHeat5 -ErrorAction SilentlyContinue)) { throw "NASCAR Heat 5 is running - close it first." }
$dst = Join-Path $GamePath ("Mods\" + $modName)
$off = Join-Path $GamePath ("Mods\_" + $modName)
$found = $false
foreach ($p in $dst, $off) { if (Test-Path -LiteralPath $p) { Remove-Item -LiteralPath $p -Recurse -Force; $found = $true; Write-Host "Removed $p" } }
if (-not $found) { Write-Host "$modName is not in the Mods folder of $GamePath" ; return }
Write-Host "Start NASCAR Heat 5 once: H5 Core then takes the mod's files out of the game (log: H5TrackLoader\core\core.log)." -ForegroundColor Green

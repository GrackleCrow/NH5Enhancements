# NH5 Enhancements - gets the "Boogity" start calls and the two flat tire sounds out of YOUR OWN copy of NASCAR '15. Started by get-nascar15-sounds.bat.
# get-nascar15-sounds.bat                                    finds both games in your Steam libraries
# get-nascar15-sounds.bat "D:\...\NASCAR 15" "D:\...\NASCAR Heat 5"
# get-nascar15-sounds.bat -Remove                            takes the files away again
param([string]$Nascar15 = "", [string]$Heat5 = "", [switch]$Remove)
$ErrorActionPreference = "Stop"
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$steam = ""
foreach ($k in @("HKCU:\Software\Valve\Steam", "HKLM:\SOFTWARE\WOW6432Node\Valve\Steam", "HKLM:\SOFTWARE\Valve\Steam")) {
  if ($steam -eq "" -and (Test-Path $k)) {
    $p = Get-ItemProperty $k -ErrorAction SilentlyContinue
    if ($p.SteamPath) { $steam = $p.SteamPath -replace "/", "\" } elseif ($p.InstallPath) { $steam = $p.InstallPath }
  }
}
Add-Type -TypeDefinition ([IO.File]::ReadAllText((Join-Path $here "Nascar15Sounds.cs")))
$e = [Nascar15Sounds]::Run($here, $steam, $Nascar15, $Heat5, $Remove.IsPresent)
# not in the Steam libraries: ask
if ($e -like "NASCAR Heat 5 was not found*") {
  $Heat5 = (Read-Host "NASCAR Heat 5 was not found. Paste its folder (the one with NASCARHeat5.exe)").Trim().Trim('"')
  $e = [Nascar15Sounds]::Run($here, $steam, $Nascar15, $Heat5, $Remove.IsPresent)
}
if ($e -like "NASCAR '15 was not found*") {
  $Nascar15 = (Read-Host "NASCAR '15 was not found. Paste its folder (the one with the data folder)").Trim().Trim('"')
  $e = [Nascar15Sounds]::Run($here, $steam, $Nascar15, $Heat5, $Remove.IsPresent)
}
if ($e -ne "") { Write-Host $e -ForegroundColor Red; exit 1 }
exit 0

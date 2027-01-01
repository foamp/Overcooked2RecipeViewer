param(
 [string]$GameDir,
 [string]$AssetPython,
 [string]$InstallRoot
)
$ErrorActionPreference='Stop'
$root=$PSScriptRoot
if(!$GameDir){
 $steam=(Get-ItemProperty -LiteralPath 'HKCU:\Software\Valve\Steam' -ErrorAction SilentlyContinue).SteamPath
 if($steam){$libraries=@($steam);$vdf=Join-Path $steam 'steamapps\libraryfolders.vdf';if(Test-Path -LiteralPath $vdf){$libraries+=([regex]::Matches([IO.File]::ReadAllText($vdf),'"path"\s+"([^"]+)"')|ForEach-Object{$_.Groups[1].Value.Replace('\\','\')})};foreach($lib in $libraries){$candidate=Join-Path $lib 'steamapps\common\Overcooked! 2';if(Test-Path -LiteralPath (Join-Path $candidate 'Overcooked2_Data\Managed\Assembly-CSharp.dll')){$GameDir=$candidate;break}}}
 if(!$GameDir){$GameDir=(Read-Host 'Enter Overcooked! 2 game folder').Trim('"')}
}
$game=(Resolve-Path -LiteralPath $GameDir).Path
if(!(Test-Path -LiteralPath (Join-Path $game 'Overcooked2_Data\Managed\Assembly-CSharp.dll'))){throw 'Invalid Overcooked! 2 folder.'}
if(!(Test-Path -LiteralPath (Join-Path $game 'BepInEx\core\BepInEx.dll'))){throw 'Install BepInEx 5 first.'}
if(!$InstallRoot){$InstallRoot=Join-Path $game 'BepInEx'}
$dest=[IO.Path]::GetFullPath($InstallRoot)
$dll=Join-Path $root 'Overcooked2RecipeViewer.dll'
if(!(Test-Path -LiteralPath $dll)){throw 'Use the release install package containing the prebuilt DLL, not the source archive.'}
$expected=(Get-Content -LiteralPath (Join-Path $root 'SHA256.txt') -TotalCount 1).Split(' ')[0]
if((Get-FileHash -LiteralPath $dll -Algorithm SHA256).Hash -ne $expected){throw 'Packaged DLL hash mismatch.'}
function Assert-GameClosed {if(Get-Process -Name 'Overcooked2','Overcooked! 2' -ErrorAction SilentlyContinue){throw 'Close Overcooked! 2 before installing.'}}
Assert-GameClosed
if(!$AssetPython){
 $venv=Join-Path $root '.venv'
 $AssetPython=Join-Path $venv 'Scripts\python.exe'
 if(!(Test-Path -LiteralPath $AssetPython)){
  if(!(Get-Command py -ErrorAction SilentlyContinue)){throw 'Install Python 3.12 from python.org, then rerun Install.cmd.'}
  & py -3.12 -m venv $venv
  if($LASTEXITCODE){throw 'Python 3.12 is required. Install it from python.org.'}
 }
 & $AssetPython -m pip install --only-binary=:all: -r (Join-Path $root 'tools\requirements.txt')
 if($LASTEXITCODE){throw 'Could not install pinned extraction tools. No game files changed.'}
}
if(!(Test-Path -LiteralPath $AssetPython)){throw 'Python executable not found.'}
Write-Host 'Preparing recipe images locally from your own game. This may take a few minutes.'
& (Join-Path $root 'tools\Prepare-Assets.ps1') -GameDir $game -AssetPython $AssetPython -Refresh
Assert-GameClosed
$plugins=Join-Path $dest 'plugins'
$config=Join-Path $dest 'config'
$targetDll=Join-Path $plugins 'Overcooked2RecipeViewer.dll'
$targetAssets=Join-Path $config 'Overcooked2RecipeViewer-assets'
# Stop on an alternate copy rather than overwrite another mod or create two equal GUIDs.
if(Test-Path -LiteralPath $plugins){foreach($other in Get-ChildItem -LiteralPath $plugins -Recurse -File -Filter '*.dll'){if($other.FullName -ne $targetDll){$text=[Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($other.FullName));if($text.Contains('io.github.overcooked2.recipepreview')){throw "Possible duplicate RecipeViewer DLL: $($other.FullName). Move it outside plugins first."}}}}
$backup=Join-Path $dest ('RecipeViewer-backups\'+[guid]::NewGuid().ToString('N'))
$stage=Join-Path $backup 'staging'
[void][IO.Directory]::CreateDirectory($stage)
[void][IO.Directory]::CreateDirectory($plugins)
[void][IO.Directory]::CreateDirectory($config)
Copy-Item -LiteralPath (Join-Path $root 'src\Assets') -Destination (Join-Path $stage 'assets') -Recurse
Copy-Item -LiteralPath $dll -Destination (Join-Path $stage 'plugin.dll')
Assert-GameClosed
$oldDll=$false;$oldAssets=$false;$newAssets=$false;$newDll=$false
try {
 if(Test-Path -LiteralPath $targetDll){[IO.File]::Move($targetDll,(Join-Path $backup 'previous.dll'));$oldDll=$true}
 if(Test-Path -LiteralPath $targetAssets){[IO.Directory]::Move($targetAssets,(Join-Path $backup 'previous-assets'));$oldAssets=$true}
 [IO.Directory]::Move((Join-Path $stage 'assets'),$targetAssets);$newAssets=$true
 [IO.File]::Move((Join-Path $stage 'plugin.dll'),$targetDll);$newDll=$true
 if((Get-FileHash -LiteralPath $targetDll -Algorithm SHA256).Hash -ne $expected){throw 'Installed DLL hash mismatch.'}
} catch {
 if($newDll){[IO.File]::Move($targetDll,(Join-Path $backup 'failed.dll'))}
 if($newAssets){[IO.Directory]::Move($targetAssets,(Join-Path $backup 'failed-assets'))}
 if($oldDll){[IO.File]::Move((Join-Path $backup 'previous.dll'),$targetDll)}
 if($oldAssets){[IO.Directory]::Move((Join-Path $backup 'previous-assets'),$targetAssets)}
 throw
}
Write-Host ('Installed: '+$targetDll)
Write-Host ('Local artwork: '+$targetAssets)
Write-Host ('Backup: '+$backup)
Write-Host 'Done. Existing config and match history unchanged.'

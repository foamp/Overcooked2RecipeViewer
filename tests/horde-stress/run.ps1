param(
  [Parameter(Mandatory=$true)][string]$GameDir
)
$ErrorActionPreference = 'Stop'
$source = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..\..')).Path
$game = (Resolve-Path -LiteralPath $GameDir).Path
$stream = Join-Path $game 'Overcooked2_Data\StreamingAssets\Windows'
$assembly = Join-Path $game 'Overcooked2_Data\Managed\Assembly-CSharp.dll'
if (!(Test-Path -LiteralPath $stream -PathType Container) -or !(Test-Path -LiteralPath $assembly -PathType Leaf)) {
  throw 'A legally installed Overcooked! 2 game directory is required.'
}
$base = Join-Path ([IO.Path]::GetTempPath()) ('oc2-horde-stress-' + [Guid]::NewGuid().ToString('N'))
$testGame = Join-Path $base 'GameFixture'
$streamParent = Join-Path $testGame 'Overcooked2_Data\StreamingAssets'
$managed = Join-Path $testGame 'Overcooked2_Data\Managed'
New-Item -ItemType Directory -Path $streamParent,$managed -Force | Out-Null
# The only shared path is a directory junction to the official bundle directory.
# The production parser only opens these files for read access; cache and all
# test-authored map bundles are in the separate temporary fixture directory.
New-Item -ItemType Junction -Path (Join-Path $streamParent 'Windows') -Target $stream | Out-Null
Copy-Item -LiteralPath $assembly -Destination (Join-Path $managed 'Assembly-CSharp.dll')
Copy-Item -LiteralPath (Join-Path $PSScriptRoot '..\complex-stress\Stress.csproj.txt') -Destination (Join-Path $base 'Stress.csproj')
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Program.cs.txt') -Destination (Join-Path $base 'Program.cs')
# Python is for test fixture authoring only; neither the distributed DLL nor the
# player-side extraction runtime needs it. The fixture uses standard library only.
$python = Get-Command py -ErrorAction SilentlyContinue
if ($python) { & py -3 (Join-Path $PSScriptRoot 'generate.py') $base }
else { & python (Join-Path $PSScriptRoot 'generate.py') $base }
if ($LASTEXITCODE -ne 0) { throw 'Synthetic UnityFS generation failed.' }
"Fixture: $base" | Tee-Object -FilePath (Join-Path $base 'source-hashes.txt')
Get-ChildItem -LiteralPath (Join-Path $source 'src\Extraction') -Filter '*.cs' |
  Get-FileHash | Format-Table -AutoSize | Out-String -Width 240 |
  Add-Content -LiteralPath (Join-Path $base 'source-hashes.txt')
& dotnet build (Join-Path $base 'Stress.csproj') "-p:GameDir=$game" "-p:SourceRoot=$source" --nologo -v:minimal
if ($LASTEXITCODE -ne 0) { throw 'Harness build failed.' }
& dotnet (Join-Path $base 'bin\Debug\net8.0\Stress.dll') $base $game |
  Tee-Object -FilePath (Join-Path $base 'stress.log')
$code = $LASTEXITCODE
Write-Host "Evidence retained: $base"
exit $code


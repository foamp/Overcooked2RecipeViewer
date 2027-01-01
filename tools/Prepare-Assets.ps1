param(
    [Parameter(Mandatory=$true)][string]$GameDir,
    [string]$AssetPython="python",
    [string]$ImagePython="",
    [switch]$Refresh,
    [switch]$ReferenceInstallation
)
$ErrorActionPreference='Stop'
if(!$ImagePython){$ImagePython=$AssetPython}
$root=(Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$game=(Resolve-Path -LiteralPath $GameDir).Path
if(!(Test-Path -LiteralPath (Join-Path $game 'Overcooked2_Data\Managed\Assembly-CSharp.dll'))){throw 'Invalid Overcooked! 2 game directory.'}
$asset=Join-Path $root 'src\Assets'
if(Test-Path -LiteralPath $asset){if(!$Refresh){throw 'Existing generated assets found. Use -Refresh to preserve them as a local backup before replacement.'}}
$generated=Join-Path $root '.local-assets'
$stage=Join-Path $generated ([guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($stage)
$catalog=Join-Path $stage 'catalog.json'
$raw=Join-Path $stage 'raw-cards'
$normalized=Join-Path $stage 'Assets'
$cardOutput=Join-Path $normalized 'cards'
$alpha=Join-Path $stage 'alpha-bounds.csv'
function Run-Python([string]$exe,[string[]]$params){
    & $exe @params
    if($LASTEXITCODE -ne 0){throw "Asset preparation failed (exit $LASTEXITCODE). Original generated assets untouched."}
}
Run-Python $AssetPython @((Join-Path $PSScriptRoot 'extract_catalog.py'),'--game',$game,'--out',$catalog)
$verifyArgs=@((Join-Path $PSScriptRoot 'verify_catalog.py'),$catalog)
if($ReferenceInstallation){$verifyArgs+='--reference-installation'}
Run-Python $AssetPython $verifyArgs
Run-Python $AssetPython @((Join-Path $PSScriptRoot 'extract_cards.py'),'--game',$game,'--catalog',$catalog,'--out',$raw,'--coin')
Run-Python $AssetPython @((Join-Path $PSScriptRoot 'verify_cards.py'),'--catalog',$catalog,'--cards',$raw)
[void][IO.Directory]::CreateDirectory($normalized)
Run-Python $ImagePython @((Join-Path $PSScriptRoot 'normalize_cards.py'),'--input',$raw,'--output',$cardOutput,'--alpha',$alpha)
Run-Python $AssetPython @((Join-Path $PSScriptRoot 'verify_cards.py'),'--catalog',$catalog,'--cards',$cardOutput)
Copy-Item -LiteralPath $catalog -Destination (Join-Path $normalized 'catalog.json')
# Only replace the generated project data, never anything in the game install.
if(Test-Path -LiteralPath $asset){
    $checked=(Resolve-Path -LiteralPath $asset).Path
    if($checked -ne (Join-Path $root 'src\Assets')){throw 'Unexpected asset directory.'}
    $backup=Join-Path $stage 'previous-assets'
    Move-Item -LiteralPath $checked -Destination $backup
}
[void][IO.Directory]::CreateDirectory((Split-Path -Parent $asset))
[void][IO.Directory]::CreateDirectory((Join-Path $root "tests"))
[IO.Directory]::Move($normalized,$asset)
Copy-Item -LiteralPath $alpha -Destination (Join-Path $root 'tests\alpha-bounds.csv') -Force
Write-Host 'Local game data prepared. Do not upload generated assets or exports.'

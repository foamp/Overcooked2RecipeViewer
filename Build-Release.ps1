param([Parameter(Mandatory=$true)][string]$GameDir)
$ErrorActionPreference='Stop'
$root=$PSScriptRoot
& dotnet build (Join-Path $root 'src\RecipeViewer.csproj') -c Release "-p:GameDir=$GameDir"
if($LASTEXITCODE){throw 'Build failed'}
$release=Join-Path $root 'dist\public-v1.5.9'
if(Test-Path -LiteralPath $release){throw 'Existing package directory. Choose a fresh working tree or move the old package.'}
[void][IO.Directory]::CreateDirectory($release)
$dll=Join-Path $root 'src\bin\Release\net35\Overcooked2RecipeViewer.dll'
Copy-Item -LiteralPath $dll -Destination $release
foreach($file in @('Install.cmd','Install.ps1','LICENSE','LICENSE-MIT','README.md','BUILD.md')){Copy-Item -LiteralPath (Join-Path $root $file) -Destination $release}
$tools=Join-Path $release 'tools';[void][IO.Directory]::CreateDirectory($tools)
foreach($file in @('Prepare-Assets.ps1','extract_cards.py','extract_catalog.py','normalize_cards.py','reference-size-hints.json','requirements.txt','verify_cards.py','verify_catalog.py')){Copy-Item -LiteralPath (Join-Path $root ('tools\'+$file)) -Destination $tools}
$sha=(Get-FileHash -LiteralPath $dll -Algorithm SHA256).Hash
Set-Content -LiteralPath (Join-Path $release 'SHA256.txt') -Value ($sha+'  Overcooked2RecipeViewer.dll') -Encoding ascii
Compress-Archive -LiteralPath @(Get-ChildItem -LiteralPath $release | ForEach-Object FullName) -DestinationPath (Join-Path $root 'dist\Overcooked2RecipeViewer-v1.5.9-install.zip')

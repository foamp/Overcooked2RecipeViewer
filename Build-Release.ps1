param([Parameter(Mandatory=$true)][string]$GameDir)
$ErrorActionPreference='Stop'
$root=$PSScriptRoot
& dotnet build (Join-Path $root 'src\RecipeViewer.csproj') -c Release "-p:GameDir=$GameDir"
if($LASTEXITCODE){throw 'Build failed'}
$dll=Join-Path $root 'src\bin\Release\net35\Overcooked2RecipeViewer.dll'
$dist=Join-Path $root 'dist'
[void][IO.Directory]::CreateDirectory($dist)
$output=Join-Path $dist 'Overcooked2RecipeViewer-v1.6.1-modhub.zip'
if(Test-Path -LiteralPath $output){throw 'Existing release archive; move it before rebuilding.'}
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip=[IO.Compression.ZipFile]::Open($output,[IO.Compression.ZipArchiveMode]::Create)
try{
 [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$dll,'BepInEx/plugins/Overcooked2RecipeViewer.dll',[IO.Compression.CompressionLevel]::Optimal)
}finally{$zip.Dispose()}
Get-FileHash -LiteralPath $dll,$output -Algorithm SHA256

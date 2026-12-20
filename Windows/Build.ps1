$ErrorActionPreference='Stop'
$version=(Get-Content (Join-Path $PSScriptRoot VERSION) -Raw).Trim()
if($version -notmatch '^\d+\.\d+\.\d+$'){throw 'Use a three-part version'}
& (Join-Path $PSScriptRoot 'Get-SDL.ps1')
$destination=Join-Path $PSScriptRoot "Release\$version"
foreach ($name in @('Hub','Pad')){
  $project=Join-Path $PSScriptRoot $name
  dotnet publish $project --configuration Release -o $destination -p:DebugType=None -p:DebugSymbols=false
  if ($LASTEXITCODE -ne 0){throw "Build failed for $name"}
  $actual=(Get-Item (Join-Path $destination "Vibe$name.exe")).VersionInfo.ProductVersion.Split('+')[0]
  if($actual -ne $version){throw "Unexpected version $actual"}
}
Copy-Item (Join-Path $PSScriptRoot VERSION) -Destination $destination -Force
Write-Output "Built VibeHub and Vibe Pad $version in $destination"

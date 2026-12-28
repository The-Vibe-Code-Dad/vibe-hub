# Start from PowerShell 7 on Windows x64 with the .NET 10 SDK, Edge and WebView2.
$ErrorActionPreference='Stop'
$source=(Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
# The library rejects any ancestor named Windows, including the source folder.
$labRoot=if ((Split-Path $source -Leaf) -eq 'Windows') {Split-Path $source -Parent} else {$source}
$lab=Join-Path $labRoot ('work\case-'+[Guid]::NewGuid().ToString('N'))
$previous=@{}
foreach($key in 'VIBE_TEST_DATA','WINGAMES','VIBE_LAB','VIBE_PAIR_CHILD','VIBE_CARE_CHECKS','VIBE_PRIORITY_CHECKS','VIBE_STARTUP_CHECKS','VIBE_LAUNCH_CHECKS','VIBE_ROM_CHECKS'){
    $previous[$key]=[Environment]::GetEnvironmentVariable($key)
}
try {
    $env:VIBE_TEST_DATA=[IO.Directory]::CreateDirectory($lab).FullName
    $env:WINGAMES=$source
    $env:VIBE_LAB='1'
    $env:VIBE_PAIR_CHILD=$null
    $env:VIBE_CARE_CHECKS=$env:VIBE_PRIORITY_CHECKS=$env:VIBE_STARTUP_CHECKS=$env:VIBE_LAUNCH_CHECKS=$env:VIBE_ROM_CHECKS=$null
    [IO.File]::WriteAllText((Join-Path $lab '.vibehubignore'),'')
    dotnet build "$PSScriptRoot/Tests.csproj" -c Release -v:q
    if($LASTEXITCODE){throw 'Test build failed'}
    $exe=Join-Path $PSScriptRoot 'bin/Release/net10.0-windows10.0.19041.0/win-x64/VibeTests.exe'
    foreach($check in 'library-checks','flow-checks','guide-checks','profile-checks','credit-checks','emulators','firmware-checks','controller-pointer','dolphin-pointer','tv-sections'){
        $env:VIBE_TEST_DATA=[IO.Directory]::CreateDirectory((Join-Path $lab $check)).FullName
        & $exe "--$check"
        if($LASTEXITCODE){throw "$check failed"}
    }
    foreach($check in 'PRIORITY','CARE','STARTUP','LAUNCH'){
        $name="VIBE_$($check)_CHECKS"
        $env:VIBE_TEST_DATA=[IO.Directory]::CreateDirectory((Join-Path $lab $check)).FullName
        [Environment]::SetEnvironmentVariable($name, $(if($check -eq 'STARTUP'){'smoke'}else{'1'}))
        try {
            & $exe
            if($LASTEXITCODE){throw "See $env:VIBE_TEST_DATA/report.log"}
        } finally {
            [Environment]::SetEnvironmentVariable($name, $null)
        }
    }
    $env:VIBE_TEST_DATA=$lab
    & $exe
    if($LASTEXITCODE){throw "See $lab/report.log"}
} finally {
    foreach($key in $previous.Keys){
        if ($null -eq $previous[$key]) {
            Remove-Item -LiteralPath "Env:\$key" -ErrorAction SilentlyContinue
        } else {
            [Environment]::SetEnvironmentVariable($key,$previous[$key])
        }
    }
}

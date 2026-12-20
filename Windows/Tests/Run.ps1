# Start from PowerShell 7 on Windows x64 with the .NET 8 SDK, Edge and WebView2.
$ErrorActionPreference='Stop'
$source=(Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$lab=Join-Path $source ('work\case-'+[Guid]::NewGuid().ToString('N'))
$previous=@{}
foreach($key in 'VIBE_TEST_DATA','WINGAMES','VIBE_LAB','VIBE_PAIR_CHILD'){
    $previous[$key]=[Environment]::GetEnvironmentVariable($key)
}
try {
    $env:VIBE_TEST_DATA=[IO.Directory]::CreateDirectory($lab).FullName
    $env:WINGAMES=$source
    $env:VIBE_LAB='1'
    $env:VIBE_PAIR_CHILD=$null
    [IO.File]::WriteAllText((Join-Path $source 'work/.vibehubignore'),'')
    dotnet build "$PSScriptRoot/Tests.csproj" -c Release -v:q
    if($LASTEXITCODE){throw 'Test build failed'}
    $exe=Join-Path $PSScriptRoot 'bin/Release/net8.0-windows10.0.19041.0/win-x64/VibeTests.exe'
    foreach($check in 'library-checks','flow-checks','guide-checks','dolphin-pointer','tv-sections'){
        $env:VIBE_TEST_DATA=[IO.Directory]::CreateDirectory((Join-Path $lab $check)).FullName
        & $exe "--$check"
        if($LASTEXITCODE){throw "$check failed"}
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

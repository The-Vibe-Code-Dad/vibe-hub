# Restore the same verified x64 controller runtime for both desktop apps.
$ErrorActionPreference = 'Stop'
$dir = Join-Path $PSScriptRoot 'native'
$runtime = Join-Path $dir 'SDL2.dll'
$notice = Join-Path $dir 'README-SDL.txt'
if ((Test-Path -LiteralPath $runtime) -and (Test-Path -LiteralPath $notice) -and
    (Get-FileHash -LiteralPath $runtime).Hash -eq 'B37740A72A7A9706216DF9F0134894BB7A850B356FD149398C67D874CBCFACB4' -and
    (Get-FileHash -LiteralPath $notice).Hash -eq 'F17D8919136F9627468B4DFFBD7BDDD188EF2AAA8ED21914D2107D1C759E99D7') {return}
New-Item -ItemType Directory -Force -Path $dir | Out-Null
$zip = Join-Path $dir 'SDL2-2.32.10-win32-x64.zip'
Invoke-WebRequest -UseBasicParsing -Uri 'https://github.com/libsdl-org/SDL/releases/download/release-2.32.10/SDL2-2.32.10-win32-x64.zip' -OutFile $zip
if ((Get-FileHash -LiteralPath $zip).Hash -ne '6CF9706EEFD0A4A06DC764007934D428AFAF029FABDD408A9E646048C91E18FB') {throw 'SDL download verification failed'}
Expand-Archive -LiteralPath $zip -DestinationPath $dir -Force


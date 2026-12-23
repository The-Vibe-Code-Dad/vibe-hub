#requires -Version 7.4
# Load only the Hub assembly. All settings, slots and paths belong to a new lab.
param([Parameter(Mandatory)][string]$Root)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$directory = [IO.Directory]::CreateTempSubdirectory('VibeUpscale-').FullName
$previousLab = $env:VIBE_LAB
$previousData = $env:VIBE_TEST_DATA
function Confirm-Upscale([bool]$condition, [string]$name) {
    if (!$condition) { throw "Failed $name" }
    Write-Output "PASS $name"
}
try {
    $env:VIBE_LAB = '1'
    $env:VIBE_TEST_DATA = $directory
    $code = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Resolve-Path "$Root/VibeHub.dll").Path))
    $environment = $code.GetType('Env',$true)
    if ($environment::Data -ne $directory) { throw 'Test data isolation failed' }
    $store = [Activator]::CreateInstance($code.GetType('ResumeStore'),@($directory))
    $setup = [Activator]::CreateInstance($code.GetType('Setup'))
    $profiles = $code.GetType('Profiles')
    $game = [Activator]::CreateInstance($code.GetType('Title'),@(
      'sample','Sample','Game Boy Advance',"$directory/Sample.gba",'rom',$true,'','','','',[string[]]@(),[long]0,''))
    $display = [Drawing.Size]::new(1280,720)
    $slot = $store.Slot('first',$game)
    function Get-LaunchOptions([string]$exe,[string]$target,[string]$template='"{rom}"',[bool]$on=$true) {
        $setup.overrides['sample'] = [Activator]::CreateInstance($code.GetType('Player'),@("$directory\$exe.exe",$template))
        $store.Arguments('first',$game,$setup,$false,$true,$true,0,$false,$on,$display,$target)
    }
    $config = 'video_driver = "vulkan"' + [Environment]::NewLine + 'video_shader_enable = "false"'
    [IO.File]::WriteAllText("$directory/retroarch.cfg",$config)
    $shaders = [IO.Directory]::CreateDirectory("$directory/shaders/shaders_slang").FullName
    [IO.File]::WriteAllText("$shaders/stock.slang",'fixture')
    $mupen = '-L "cores/mupen64plus_next_libretro.dll" "{rom}"'
    $pixel = '-L "cores/gambatte_libretro.dll" "{rom}"'
    $fingerprint = ''
    foreach ($row in @(@('720',2,5,3,1280,960),@('1080',3,7,4,1920,1440),@('1440',4,9,5,2560,1920),@('2160',6,14,8,3840,2880))) {
        $target,$dolphin,$gba,$psp,$wide,$standard = $row
        $argsD = Get-LaunchOptions 'Dolphin' $target
        $argsG = Get-LaunchOptions 'mGBA' $target
        Confirm-Upscale ($argsD.Contains("InternalResolution=$dolphin ") -and $argsD.Contains('--user=') -and
          $argsG.Contains("videoScale=$gba ") -and $argsG.Contains('savegamePath=') -and
          (Get-LaunchOptions 'PPSSPPWindows64' $target) -eq " --resolution-scale=$psp") "Dolphin, mGBA and PPSSPP at $target"
        $extra = Get-LaunchOptions 'retroarch' $target $mupen
        $opt = [IO.File]::ReadAllText("$slot/upscale.opt")
        Confirm-Upscale ($opt.Contains($wide.ToString()+'x'+$target) -and $opt.Contains($standard.ToString()+'x'+$target) -and
            $extra.Contains('--appendconfig=') -and [IO.File]::ReadAllText("$slot/vibe.cfg").Contains('core_options_path')) "Mupen64Plus-Next at $target"
        $extra = Get-LaunchOptions 'retroarch' $target $pixel
        $preset = [IO.File]::ReadAllText("$slot/upscale.slangp")
        $stamp = [IO.File]::ReadAllText("$slot/core.id")
        if (!$fingerprint) { $fingerprint = $stamp }
        Confirm-Upscale ($extra.Contains('--set-shader=') -and $preset.Contains("scale_x0 = $wide") -and
          $preset.Contains("scale_y0 = $target") -and $stamp -eq $fingerprint -and
          [IO.File]::ReadAllText("$slot/vibe.cfg").Contains('video_fullscreen_x = "0"')) "Fixed buffer and stable checkpoint identity at $target"
    }
    $off = Get-LaunchOptions 'retroarch' '2160' $pixel $false
    $reset = [IO.File]::ReadAllText("$slot/vibe.cfg")
    Confirm-Upscale (!$off.Contains('--set-shader=') -and !$reset.Contains('video_') -and
        $reset.Contains('savefile_directory') -and [IO.File]::ReadAllText("$directory/retroarch.cfg") -eq $config) 'Off and original settings'
    Confirm-Upscale ((Get-LaunchOptions 'retroarch' '720' ($pixel+' --set-shader=custom')) -notmatch 'set-shader' -and
        (Get-LaunchOptions 'Dolphin' '2160' '-C Graphics.Settings.InternalResolution=1') -notmatch 'InternalResolution' -and
        (Get-LaunchOptions 'PPSSPP' '720' '--resolution-scale=1') -eq '' -and
        (Get-LaunchOptions 'Dolphin' '900') -match 'InternalResolution=0' -and
        (Get-LaunchOptions 'other' '1080') -eq '') 'Custom arguments, invalid targets and unsupported programs'
    $book = [System.Text.Json.Nodes.JsonNode]::Parse('{"current":"first","players":[{"id":"first","name":"One"},{"id":"second","name":"Two"}]}')
    $profiles::Write($book)
    $row = [System.Text.Json.Nodes.JsonNode]::Parse('{"id":"first","meta":{"sample":{"upscaleTarget":"1440"}}}')
    [void]$profiles::SavePlayer('first',$row,$false)
    [IO.File]::WriteAllText("$directory/profiles.json.tmp",'{')
    $book = $profiles::Read()
    $blocked = $false
    try { [void]$profiles::SavePlayer('second',$row,$false) } catch { $blocked = $true }
    Confirm-Upscale ($blocked -and $profiles::Get($book,'first')['meta']['sample']['upscaleTarget'].ToString() -eq '1440' -and
      $null -eq $profiles::Get($book,'second')['meta']) 'Owner isolation and interrupted save'
} finally {
    $env:VIBE_LAB = $previousLab
    $env:VIBE_TEST_DATA = $previousData
    $path = (Resolve-Path -LiteralPath $directory).Path
    if ($path -eq $directory -and (Split-Path $path -Parent) -eq [IO.Path]::GetTempPath().TrimEnd('\') -and
        (Split-Path $path -Leaf) -like 'VibeUpscale-*') {
        Remove-Item -LiteralPath $path -Recurse -Force
    }
}

#requires -Version 7.4
<#
Run with pwsh -NoProfile -File .\Check-GameBoy.ps1 [-Root path] [-Baseline]
Use only a trusted local VibeHub build. The DLL is read into memory without starting Hub.
All generated data lives under a unique, marked work folder next to outputs.
No game file is opened or created. No executable, player or core is started.
#>
[CmdletBinding()]
param(
    [string]$Root = (Join-Path $env:LOCALAPPDATA 'Programs\Vibe PC'),
    [switch]$Baseline
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
function Confirm-Condition([bool]$Value, [string]$Meaning) {
    if (-not $Value) { throw "FAIL  $Meaning" }
    Write-Output "PASS  $Meaning"
}
$version = (Get-Content -LiteralPath (Join-Path $Root VERSION) -Raw).Trim()
if ($Baseline -and $version -ne '2.10.1') { throw 'Baseline mode is for VibeHub 2.10.1.' }
$libPath = (Resolve-Path -LiteralPath (Join-Path $Root 'VibeHub.dll')).Path
$catalogPath = (Resolve-Path -LiteralPath (Join-Path $Root 'ui\emulators.json')).Path
$workspace = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\work'))
$run = [string](Join-Path $workspace ('gb-fixture-' + [guid]::NewGuid().ToString('N')))
[void][IO.Directory]::CreateDirectory($run)
[IO.File]::WriteAllText((Join-Path $run '.vibehubignore'),'')
Write-Output "VibeHub $version  |  isolated native checks"
$previousBase = [AppContext]::GetData('APP_CONTEXT_BASE_DIRECTORY')
$previousLab = $env:VIBE_LAB
$previousData = $env:VIBE_TEST_DATA
try {
    $env:VIBE_LAB = '1'
    $env:VIBE_TEST_DATA = Join-Path $run 'Lab'
    [void][IO.Directory]::CreateDirectory((Join-Path $run 'ui'))
    [IO.File]::Copy($catalogPath,(Join-Path $run 'ui\emulators.json'))
    [AppContext]::SetData('APP_CONTEXT_BASE_DIRECTORY',$run)
    $code = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($libPath))
    $envType = $code.GetType('Env',$true)
    if ($envType::Data -ne $env:VIBE_TEST_DATA -or $envType::Root -ne $run) { throw 'Unexpected lab paths' }
    $lib = $code.GetType('Library',$true)
    $guide = $code.GetType('GuideWindow',$true)
    $player = $code.GetType('Player',$true)
    $storeType = $code.GetType('ResumeStore',$true)
    $setup = [Activator]::CreateInstance($code.GetType('Setup',$true))
    # File-existence sentinels only. Keep the fake paths out of real discovery.
    $programs = [IO.Directory]::CreateDirectory((Join-Path $run 'Demo Player')).FullName
    $exe = [string](Join-Path $programs 'retroarch.exe')
    $cores = [IO.Directory]::CreateDirectory((Join-Path $programs 'cores')).FullName
    $core = Join-Path $cores 'gambatte_libretro.dll'
    [IO.File]::WriteAllText($exe,'test stub')
    [IO.File]::WriteAllText($core,'test stub')
    $game = [Activator]::CreateInstance($code.GetType('Title',$true),@(
        'demo-1','Demo Game','Game Boy',[string](Join-Path $run 'Sample (A + B).gb'),
        'rom',$true,'','','','',[string[]]@(),[long]0
    ))
    $valid = [Activator]::CreateInstance($player,@($exe,('-L "' + $core + '" "{rom}"')))
    $missing = [Activator]::CreateInstance($player,@($exe,'-L "absent.dll" "{rom}"'))
    $noCore = [Activator]::CreateInstance($player,@($exe,'"{rom}"'))
    $setup.sources.Add([Activator]::CreateInstance($code.GetType('Source',$true),@($programs,'',$false,'')))
    $matcher = [Activator]::CreateInstance($lib)
    $matcher.Recommend($setup,$true)
    $found = @($matcher.suggestions['Game Boy'] | Where-Object { $_.installed })
    Confirm-Condition ($found.Count -eq 1 -and $found[0].player.exe -eq $exe -and
        $found[0].player.args.Contains(('"' + $core + '"')) -and $found[0].player.args.Contains('"{rom}"')) 'Discovery quotes both core and ROM without selecting the recommendation'
    Confirm-Condition ($null -eq $setup.For($game)) 'No selection resolves to no emulator'
    Confirm-Condition ($lib::Available($valid) -and -not $lib::Available($missing)) 'Quoted core path works and missing DLL fails'
    $setup.players[$game.platform] = $valid
    $setup.overrides[$game.id] = $missing
    Confirm-Condition ([object]::ReferenceEquals($setup.For($game),$missing)) 'Stale game override still takes precedence'
    [void]$setup.overrides.Remove($game.id)
    Confirm-Condition ([object]::ReferenceEquals($setup.For($game),$valid)) 'Removing the override restores the platform choice'
    $coreless = $lib::Available($noCore)
    Write-Output "INFO  Available() with no -L or --libretro = $coreless. Check the ROM launch gate separately."
    if ($Baseline) { Confirm-Condition $coreless 'Reproduced the 2.10.1 coreless availability result' }

    # Exercise the real compiled config writer against two synthetic owners.
    $store = [Activator]::CreateInstance($storeType,@($run))
    $paths = @()
    $presentation = $true
    foreach ($who in 'test-a','test-b') {
        $enabled = $who -eq 'test-a'
        if ($storeType.GetMethod('Arguments').GetParameters().Name -contains 'withVideo') {
            $extra = $store.Arguments($who,$game,$setup,$false,$enabled,$false,[long]0,$true)
        } else {
            $extra = $store.Arguments($who,$game,$setup,$false,$enabled,$false,[long]0)
        }
        if ($extra -notmatch '--appendconfig(?:=|\s+)"([^"]+)"') { throw 'Expected a quoted session config' }
        $file = [IO.Path]::GetFullPath($Matches[1])
        if (-not $file.StartsWith(($run+'\'),[StringComparison]::OrdinalIgnoreCase)) { throw 'Unexpected config location' }
        $paths += $file
        $fields = @{}
        foreach ($line in Get-Content -LiteralPath $file) {
            if ($line -match '^\s*(\w+)\s*=\s*"([^"]*)"') { $fields[$Matches[1]] = $Matches[2] }
        }
        $private = (Split-Path -Parent $file).Replace('\','/')
        Confirm-Condition ($fields['savefile_directory'] -eq $private -and $fields['savestate_directory'] -eq $private -and
            $fields['config_save_on_exit'] -eq 'false' -and $fields['savestate_auto_load'] -eq 'false' -and
            $fields['savestate_auto_save'] -eq $enabled.ToString()) "Private save paths, fresh start and checkpoint policy for $who"
        $full = $fields['video_fullscreen'] -eq 'true' -or $extra -match '(?:^|\s)(?:-f|--fullscreen)(?:\s|$)'
        $borderless = $fields['video_windowed_fullscreen'] -eq 'true'
        $menuOff = $fields['ui_menubar_enable'] -eq 'false'
        Write-Output "INFO  Session requests fullscreen=$full, windowed fullscreen=$borderless, menu hidden=$menuOff"
        $presentation = $presentation -and $full -and $borderless -and $menuOff
        if ($Baseline) { Confirm-Condition (-not $full -and -not $borderless -and $fields['ui_menubar_enable'] -eq 'true') '2.10.1 inherits display mode and requests the menu bar' }
    }
    Confirm-Condition ($paths.Count -eq 2 -and $paths[0] -ne $paths[1]) 'Players have separate session files'
    if ($storeType.GetMethod('Arguments').GetParameters().Name -contains 'upscale') {
        $size=[Drawing.Size]::new(1920,1080)
        $baseFile=Join-Path $programs 'retroarch.cfg'
        $baseText="video_driver = 'vulkan'`nvideo_shader_enable = 'false'`nvideo_shader_dir = ':\shaders'`n".Replace("'",'"')
        [IO.File]::WriteAllText($baseFile,$baseText)
        $preset=Join-Path $programs 'shaders\shaders_slang\pixel-art-scaling'
        [void][IO.Directory]::CreateDirectory((Join-Path $preset 'shaders'))
        $extra=$store.Arguments('test-a',$game,$setup,$false,$false)
        $file=$paths[0]
        $on=Get-Content -LiteralPath $file -Raw
        Confirm-Condition ($on.Contains('video_fullscreen_x = "0"') -and $on.Contains('video_fullscreen_y = "0"') -and
            $on.Contains('video_force_aspect = "true"') -and $on.Contains('video_scale_integer = "false"') -and
            !$on.Contains('video_fullscreen =') -and !$extra.Contains('--set-shader')) 'Default fit respects windowed mode and missing presets'
        [IO.File]::WriteAllText((Join-Path $preset 'sharp-bilinear.slangp'),'test stub')
        [IO.File]::WriteAllText((Join-Path $preset 'shaders\sharp-bilinear.slang'),'test stub')
        $extra=$store.Arguments('test-a',$game,$setup,$false,$false)
        Confirm-Condition ($extra.Contains('--set-shader="') -and $extra.Contains('sharp-bilinear.slangp"')) 'Installed Vulkan preset path is quoted'
        $extra=$store.Arguments('test-a',$game,$setup,$false,$true,$false,0,$false,$false,$size)
        $off=Get-Content -LiteralPath $file -Raw
        Confirm-Condition (!$extra.Contains('--set-shader') -and !$off.Contains('video_') -and
            $off.Contains('savestate_auto_save = "true"') -and $off.Contains('savefile_directory = ')) 'Off rewrites the launch file without stale upscaling and keeps saves'
        $extra=$store.Arguments('test-a',$game,$setup,$false,$false,$false,0,$true,$false,$size)
        $paired=Get-Content -LiteralPath $file -Raw
        Confirm-Condition ($paired.Contains('video_windowed_fullscreen = "true"') -and $paired.Contains('aspect_ratio_index = "22"') -and
            !$paired.Contains('video_scale_integer')) 'Paired Game Boy layout still works with scaling disabled'
        $cfgDir=Join-Path $programs 'config\Mupen64Plus-Next'
        [void][IO.Directory]::CreateDirectory($cfgDir)
        $original=Join-Path $cfgDir 'Mupen64Plus-Next.opt'
        $opt='mupen64plus-43screensize = "640x480"'+"`n"+'mupen64plus-aspect = "4:3"'
        [IO.File]::WriteAllText($original,$opt)
        $n64=Join-Path $cores 'mupen64plus_next_libretro.dll'
        $setup.overrides[$game.id]=[Activator]::CreateInstance($player,@($exe,('-L "'+$n64+'" "{rom}"')))
        foreach($target in @(@(1280,720,'960x720'),@(1920,1080,'1440x1080'),@(2560,1440,'1920x1440'),@(3840,2160,'2880x2160'))){
            $screen=[Drawing.Size]::new($target[0],$target[1])
            $extra=$store.Arguments('test-a',$game,$setup,$false,$false,$false,0,$false,$true,$screen)
            $config=Get-Content -LiteralPath $file -Raw
            $scaled=Get-Content -LiteralPath (Join-Path (Split-Path $file) 'upscale.opt') -Raw
            Confirm-Condition ($config.Contains('core_options_path = ') -and $scaled.Contains('mupen64plus-aspect = "4:3"') -and
                $scaled.Contains('mupen64plus-43screensize = "'+$target[2]+'"') -and
                $scaled.Contains('mupen64plus-169screensize = "'+$target[0]+'x'+$target[1]+'"')) "Mupen64Plus-Next at $($target[1])p"
        }
        $extra=$store.Arguments('test-a',$game,$setup,$false,$false,$false,0,$false,$false,$size)
        Confirm-Condition (!([IO.File]::ReadAllText($file)).Contains('core_options_path') -and
            [IO.File]::ReadAllText($original) -eq $opt -and [IO.File]::ReadAllText($baseFile) -eq $baseText) 'Off uses original, untouched core and global settings'
        foreach($app in 'Dolphin','mGBA','Other'){
            $tool=[string](Join-Path $programs ($app+'.exe'))
            $setup.overrides[$game.id]=[Activator]::CreateInstance($player,@($tool,'"{rom}"'))
            $extra=$store.Arguments('test-a',$game,$setup,$false,$false)
            $off=$store.Arguments('test-a',$game,$setup,$false,$false,$false,0,$false,$false,$size)
            if($app -eq 'Dolphin'){
                Confirm-Condition ($extra.Contains('Graphics.Settings.InternalResolution=0') -and $extra.Contains('Dolphin.Display.Fullscreen=True') -and
                   $extra.Contains('Graphics.Settings.BorderlessFullscreen=True') -and !$off.Contains('BorderlessFullscreen=') -and
                   !$off.Contains('InternalResolution=') -and $off.Contains('--user=')) 'Dolphin uses borderless fullscreen and automatic rendering resolution only when enabled'
            }elseif($app -eq 'mGBA'){
                Confirm-Condition ($extra.Contains(' -f') -and $extra.Contains('lockAspectRatio=1') -and $extra.Contains('lockIntegerScaling=0') -and
                   !$off.Contains('lockAspectRatio') -and $off.Contains('savegamePath=')) 'mGBA fits the display without stretching and keeps player paths'
            }else{Confirm-Condition (!$extra -and !$off) 'Unrecognized launchers receive no flags'}
        }
        Confirm-Condition (!$lib::ScaleArguments('dolphin','-C Graphics.Settings.InternalResolution=2').Contains('InternalResolution=')) 'Preserve explicit resolution arguments'
    }

    # Real managed geometry only. Never create, enumerate or reposition windows.
    $count = 0
    foreach ($area in @([Drawing.Rectangle]::new(0,0,1280,720),
                       [Drawing.Rectangle]::new(-1920,40,1920,1040),
                       [Drawing.Rectangle]::new(1920,-220,3840,2160))) {
        foreach ($aspect in @((16.0/9),(10.0/9))) {
            foreach ($corner in 0..3) {
                $old = 0
                foreach ($size in 0..2) {
                    $r = $guide::Inset($area,$corner,$size,$aspect)
                    $right = $r.Left + $r.Width/2 -gt $area.Left + $area.Width/2
                    $bottom = $r.Top + $r.Height/2 -gt $area.Top + $area.Height/2
                    if (-not $area.Contains($r) -or $r.Width -lt $old -or $r.Height -le 0 -or
                        $right -ne ($corner -in 0,1) -or $bottom -ne ($corner -in 1,2) -or
                        [Math]::Abs($r.Width/$r.Height - $aspect) -gt 0.015) {
                        throw "Bad inset for $area at corner $corner, size $size, aspect $aspect"
                    }
                    $old = $r.Width
                    $count++
                }
            }
        }
    }
    Confirm-Condition ($count -eq 72) '72 inset positions, sizes and aspects across three displays'
    if (-not $Baseline) {
        Confirm-Condition $presentation 'Managed session requests borderless full screen with the desktop menu hidden'
    }
} finally {
    [AppContext]::SetData('APP_CONTEXT_BASE_DIRECTORY',$previousBase)
    $env:VIBE_LAB = $previousLab
    $env:VIBE_TEST_DATA = $previousData
    # Remove only this run's newly created, marked directory.
    $resolved = (Resolve-Path -LiteralPath $run).Path
    if ((Split-Path -Parent $resolved) -eq $workspace -and $resolved -eq $run -and
        (Split-Path -Leaf $resolved) -match '^gb-fixture-[0-9a-f]{32}$' -and
        (Test-Path -LiteralPath (Join-Path $resolved '.vibehubignore') -PathType Leaf)) {
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}

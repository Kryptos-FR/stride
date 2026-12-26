<#
.SYNOPSIS
    Builds the spike: a Stride sample as an Xbox on PC game (Direct3D 12, NativeAOT, GDK), checks it and packages it.

.DESCRIPTION
    No GDK installation is needed: the tools come from Microsoft's NuGet packages. Their license applies
    (external\gdk-core\LICENSE.md); don't share the GDK's files, nor the package made here.

.PARAMETER Step
    Prepare   downloads the GDK, GameInput and GDK.NET, and copies the sample's assets
    Record    builds with the JIT, runs the checks, and writes the effects the game used into an effect log
    Publish   publishes with NativeAOT into out\layout
    Run       runs the checks on the published game, without a shader compiler, then with it
    Package   makes the .msixvc in out\package
    All of them by default, in this order.
#>
[CmdletBinding()]
param(
    [ValidateSet('Prepare', 'Record', 'Publish', 'Run', 'Package')]
    [string[]] $Step = @('Prepare', 'Record', 'Publish', 'Run', 'Package')
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

$external = Join-Path $PSScriptRoot 'external'
$out = Join-Path $PSScriptRoot 'out'
$layout = Join-Path $out 'layout'
$windowsProject = Join-Path $PSScriptRoot 'GdkSpike.Windows\GdkSpike.Windows.csproj'

function Get-Package([string] $Id, [string] $Version, [string] $Folder) {
    $target = Join-Path $external $Folder
    if (Test-Path $target) { return }
    $file = Join-Path $external "$Folder.zip"
    $name = $Id.ToLowerInvariant()
    Invoke-WebRequest "https://api.nuget.org/v3-flatcontainer/$name/$Version/$name.$Version.nupkg" -OutFile $file
    Expand-Archive $file $target
    Remove-Item $file
}

# Runs the game's checks and shows their log. The game has no console, and its exit code is the number of failed checks.
function Invoke-Checks([string] $Exe, [string] $Name, [string[]] $Options = @()) {
    $results = Join-Path $out "run-$Name"
    if (Test-Path $results) { Remove-Item $results -Recurse }
    # Lets the checks invent a gamepad
    $env:GAMEINPUT_AUTOMATION_ENABLE = '1'
    $process = Start-Process $Exe -ArgumentList (@('--test', '--output', "`"$results`"") + @($Options)) -PassThru
    $null = $process.Handle # without this, ExitCode stays empty
    if (-not $process.WaitForExit(600000)) {
        $process.Kill()
        Get-Content (Join-Path $results 'log.txt') | Write-Host
        throw "$Name did not end in 10 minutes"
    }
    if (Test-Path (Join-Path $results 'log.txt')) { Get-Content (Join-Path $results 'log.txt') | Write-Host }
    if ($process.ExitCode -ne 0) { throw ('{0} failed, exit code {1} (0x{1:X8})' -f $Name, $process.ExitCode) }
}

if ($Step -contains 'Prepare') {
    New-Item $external -ItemType Directory -Force | Out-Null
    Get-Package 'Microsoft.GDK.Core' '2604.6.7932' 'gdk-core'
    Get-Package 'Microsoft.GDK.Windows' '2604.6.7932' 'gdk-windows'
    Get-Package 'Microsoft.GameInput' '4.1.327' 'gameinput'

    # The NuGet package of GDK.NET is not on nuget.org, so its source is built with the game
    $gdkNet = Join-Path $external 'xbox-gdk-dotnet'
    if (-not (Test-Path $gdkNet)) {
        git init -q $gdkNet
        git -C $gdkNet fetch -q --depth 1 https://github.com/microsoft/XBOX-GDK-dotnet fccd82187d24384f166a0a843b2a9f9043eafc1e
        git -C $gdkNet checkout -q FETCH_HEAD
    }

    $sample = Join-Path $PSScriptRoot '..\..\samples\NewGame\NewGame\MyTemplate.Game'
    $game = Join-Path $PSScriptRoot 'GdkSpike.Game'
    foreach ($folder in 'Assets', 'Resources') {
        New-Item (Join-Path $game $folder) -ItemType Directory -Force | Out-Null
        Get-ChildItem (Join-Path $sample $folder) -File | Where-Object { $_.Name -notlike '*.LDR.*' -and $_.Name -notlike '*_ldr.*' } |
            Copy-Item -Destination (Join-Path $game $folder)
    }
    Copy-Item (Join-Path $sample 'MyTemplate.Game.sdpkg') $game
    if ((Get-Item (Join-Path $game 'Resources\skybox_texture_hdr.dds')).Length -lt 1000) {
        throw 'The skybox is a Git LFS pointer: run "git lfs pull --include samples/NewGame" first.'
    }
}

if ($Step -contains 'Record') {
    $jit = Join-Path $out 'jit'
    $effectLog = Join-Path $PSScriptRoot 'GdkSpike.Game\Assets\EffectCompileLog.sdeffectlog'
    if (Test-Path $effectLog) { Remove-Item $effectLog }
    if (Test-Path $jit) { Remove-Item $jit -Recurse }
    dotnet build $windowsProject -c Release -o $jit

    # Without an effect log the asset build misses effects. If this run passed, the one in "Run" would prove nothing.
    $passed = $true
    try { Invoke-Checks (Join-Path $jit 'GdkSpike.exe') 'control' @('--no-shader-compiler') } catch { $passed = $false; Write-Host "Failed as it should: $_" }
    if ($passed) { throw 'The game needs no shader compiler even without an effect log' }

    Invoke-Checks (Join-Path $jit 'GdkSpike.exe') 'jit' @('--record-effects')
    dotnet run --project (Join-Path $PSScriptRoot 'GdkSpike.EffectLog') -c Release -- (Join-Path $out 'run-jit\effects.bin') $effectLog
}

if ($Step -contains 'Publish') {
    # The AOT compiler looks for the C++ linker with vswhere.exe, from PATH
    $env:PATH = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer;$env:PATH"
    if (Test-Path $layout) { Remove-Item $layout -Recurse }
    dotnet publish $windowsProject -c Release -p:PublishAot=true -p:CopyOutputSymbolsToPublishDirectory=false -o $layout
    # The Stride packages bring their symbols, which must not ship
    Get-ChildItem $layout -File | Where-Object { $_.Extension -in '.pdb', '.xml' } | Remove-Item
    Get-ChildItem $layout -Recurse -File | Sort-Object Length -Descending | Select-Object -First 40 |
        ForEach-Object { '{0,12:N0}  {1}' -f $_.Length, [IO.Path]::GetRelativePath($layout, $_.FullName) } | Write-Host
}

if ($Step -contains 'Run') {
    # As on a console: no compiler, none of its libraries, and no cache of an earlier run
    $bare = Join-Path $out 'no-compiler'
    if (Test-Path $bare) { Remove-Item $bare -Recurse }
    Copy-Item $layout $bare -Recurse
    'cache', 'local', 'roaming', 'spirv_to_dxil.dll', 'spirv-cross.dll', 'stride_spirv_tools.dll', 'd3dcompiler_47.dll' |
        ForEach-Object { Join-Path $bare $_ } | Where-Object { Test-Path $_ } | Remove-Item -Recurse
    try { Invoke-Checks (Join-Path $bare 'GdkSpike.exe') 'aot-no-compiler' @('--no-shader-compiler') }
    finally { Invoke-Checks (Join-Path $layout 'GdkSpike.exe') 'aot' }
}

if ($Step -contains 'Package') {
    $makepkg = Join-Path $external 'gdk-core\native\bin\makepkg.exe'
    $package = Join-Path $out 'package'
    $map = Join-Path $out 'layout.xml'
    New-Item $package -ItemType Directory -Force | Out-Null
    # Stride writes next to the game; what a run left must not ship
    foreach ($folder in 'cache', 'local', 'roaming') {
        if (Test-Path (Join-Path $layout $folder)) { Remove-Item (Join-Path $layout $folder) -Recurse }
    }
    # Only the package of this build
    Get-ChildItem $package | Remove-Item -Recurse
    & $makepkg genmap /f $map /d $layout
    & $makepkg validate /pc /f $map /d $layout /pd $package
    & $makepkg pack /pc /f $map /d $layout /pd $package
    Get-ChildItem $package | ForEach-Object { '{0,12:N0}  {1}' -f $_.Length, $_.Name } | Write-Host
}

#!/usr/bin/env pwsh
# Builds the game for Windows and Linux, with the licences of everything inside. CI calls this same script.
# Set GODOT to a Godot 4.7.2 .NET program that has its export templates.
param(
    [Parameter(Mandatory)][string]$Output,
    # Folders with more content packs. The open set and the free sounds are always there.
    [string[]]$Packs = @()
)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$Output = (New-Item -ItemType Directory $Output -Force).FullName
$Packs = @($Packs | ForEach-Object { (Resolve-Path $_).Path })
Push-Location $PSScriptRoot
try {
    dotnet build game/Covenant.Game.csproj
    & $env:GODOT --headless --path game --import | Out-Host

    # From "4.7.2.stable.mono.official.123abc" to the name of the tag, "4.7.2-stable".
    $godot = (& $env:GODOT --version) -replace '^([\d.]+)\.([a-z]+\d*)\..*$', '$1-$2'
    $packages = (dotnet nuget locals global-packages --list) -replace '^global-packages: '
    $targets = @(
        @{ Preset = 'Linux'; Runtime = 'linux-x64'; Program = 'linux/HeroesOfTheCovenant.x86_64' }
        @{ Preset = 'Windows'; Runtime = 'win-x64'; Program = 'windows/HeroesOfTheCovenant.exe' }
    )
    foreach ($target in $targets) {
        $program = Join-Path $Output $target.Program
        $folder = Split-Path $program
        New-Item -ItemType Directory "$folder/content", "$folder/licences" -Force | Out-Null
        & $env:GODOT --headless --path game --export-release $target.Preset $program | Out-Host
        if (-not (Test-Path $program)) { throw "Godot did not export the game for $($target.Preset)." }
        Copy-Item (@('content/base', 'content/sounds') + $Packs) "$folder/content" -Recurse

        # They have to stay with the game wherever it goes.
        Copy-Item LICENSE "$folder/licences/Covenant.txt"
        Copy-Item content/sounds/SOURCES.toml "$folder/licences/Sounds.txt"
        Copy-Item LICENSES/CC-BY-4.0.txt "$folder/licences/CC-BY-4.0.txt"
        Copy-Item game/fonts/SOURCES.toml "$folder/licences/Fonts.txt"
        Copy-Item LICENSES/OFL-1.1.txt "$folder/licences/OFL-1.1.txt"
        Invoke-WebRequest "https://raw.githubusercontent.com/godotengine/godot/$godot/COPYRIGHT.txt" -OutFile "$folder/licences/Godot.txt" -MaximumRetryCount 5 -RetryIntervalSec 15
        $runtime = Get-ChildItem "$packages/microsoft.netcore.app.runtime.$($target.Runtime)" | Sort-Object LastWriteTime | Select-Object -Last 1
        Copy-Item "$runtime/LICENSE.TXT" "$folder/licences/DotNet.txt"
        Copy-Item "$runtime/THIRD-PARTY-NOTICES.TXT" "$folder/licences/DotNet-libraries.txt"
    }
}
finally {
    Pop-Location
}

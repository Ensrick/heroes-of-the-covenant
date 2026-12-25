#!/usr/bin/env pwsh
# Runs every check a pull request must pass. CI calls this same script.
# Set GODOT to a Godot 4.7.2 .NET program to include the game itself.
param(
    # How many of the four parts of the self-test play side by side. More are quicker and need more of the computer.
    [ValidateRange(1, 4)][int]$AtOnce = 1
)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
Push-Location $PSScriptRoot
try {
    dotnet format HeroesOfTheCovenant.slnx --verify-no-changes
    dotnet build HeroesOfTheCovenant.slnx -c Release
    dotnet test --solution HeroesOfTheCovenant.slnx -c Release --no-build
    dotnet run --project src/Covenant.Cli -c Release --no-build -- validate

    if ($env:GODOT) {
        dotnet build game/Covenant.Game.csproj
        # Piping makes PowerShell wait, which it does not do by itself for a program with a window.
        & $env:GODOT --headless --path game --import | Out-Host
        ./selftest.ps1 $env:GODOT -Arguments '--path', 'game' -AtOnce $AtOnce
    }
    else {
        Write-Warning 'GODOT is not set, so the game itself was not checked.'
    }
    Write-Host 'All checks passed.'
}
finally {
    Pop-Location
}

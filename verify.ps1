#!/usr/bin/env pwsh
# Runs every check a pull request must pass. CI calls this same script.
# Set GODOT to a Godot 4.7.2 .NET program to include the game itself.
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
        # Show the output before judging it.
        $PSNativeCommandUseErrorActionPreference = $false
        $output = & $env:GODOT --headless --verbose --path game '--' --smoke-test 2>&1 | Out-String
        Write-Host $output
        if ($output -notmatch 'SMOKE TEST PASSED' -or $output -match '(?m)^(SCRIPT )?ERROR:') {
            throw 'The smoke test failed or logged errors.'
        }
    }
    else {
        Write-Warning 'GODOT is not set, so the game itself was not checked.'
    }
    Write-Host 'All checks passed.'
}
finally {
    Pop-Location
}

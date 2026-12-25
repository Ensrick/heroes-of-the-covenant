#!/usr/bin/env pwsh
# Lets the game play itself, all four parts of it, and fails if one of them fails or logs an error. CI and verify.ps1 call it.
param(
    # The program: an exported game, or Godot with the project in -Arguments.
    [Parameter(Mandatory)][string]$Game,
    [string[]]$Arguments = @(),
    # How many parts play side by side. Each is a program of its own with saved games of its own, and keeps a core busy.
    [ValidateRange(1, 4)][int]$AtOnce = 1
)
$ErrorActionPreference = 'Stop'
$Game = (Get-Command $Game).Source
# The longest first, so that no long one is left for the end. SmokeTest.cs says what each of them plays.
$parts = 2, 4, 3, 1 | ForEach-Object -ThrottleLimit $AtOnce -Parallel {
    $log = Join-Path ([IO.Path]::GetTempPath()) "covenant-selftest-$([Guid]::NewGuid()).log"
    # Piping makes PowerShell wait, which it does not do by itself for a program with a window.
    $output = & $using:Game --headless --log-file $log @using:Arguments '--' --smoke-test "--part=$_/4" 2>&1 | Out-String
    [pscustomobject]@{ Number = $_; Output = $output; ExitCode = $LASTEXITCODE }
    Remove-Item $log -ErrorAction Ignore
}

# Show everything before judging it.
$parts | Sort-Object Number | ForEach-Object { Write-Host "Part $($_.Number)`n$($_.Output)" }
$failed = @($parts | Where-Object { $_.ExitCode -ne 0 -or $_.Output -cnotmatch 'SMOKE TEST PASSED' -or $_.Output -cmatch 'ERROR:' })
if (@($parts).Count -ne 4) { throw "Only $(@($parts).Count) of the 4 parts were played." }
if ($failed) { throw "These parts of the self-test failed or logged errors: $(($failed.Number | Sort-Object) -join ', ')." }

# check_natural_motion.ps1
#
# Fails the build if this mod moves the player without the player touching
# anything. Read NaturalMotion.cs first - it explains the rule and why it exists.
#
# Why this file exists: "make the mod climb better" is repeatedly answered by
# writing player rigidbody velocity straight from a gaze direction, which lets
# the player fly without touching a branch. That is the one thing this project
# does not do, so the build refuses it instead of trusting a future edit.
#
# Allowed: reading velocity (look-ahead, damping estimates, diagnostics).
# Forbidden: assigning it, or calling AddForce/MovePosition/MoveRotation on the
# player. Improve WHERE and WHEN the hands are placed instead.

[CmdletBinding()]
param(
    [string] $ProjectDir = ''
)

$ErrorActionPreference = 'Stop'
# Windows PowerShell can leave $PSScriptRoot empty while evaluating parameter defaults.
if (!$ProjectDir) { $ProjectDir = $PSScriptRoot }

$skipDirNames = @('bin', 'obj', 'scratch', '.vs', '.idea', 'node_modules')

function Remove-Comments {
    param([string] $Text)

    # Blank out comments with spaces instead of deleting them, so every match
    # keeps the same offset and line number as the real file.
    $noBlock = [regex]::Replace($Text, '(?s)/\*.*?\*/', {
            param($m)
            return [regex]::Replace($m.Value, '[^\r\n]', ' ')
        })

    return [regex]::Replace($noBlock, '//[^\r\n]*', {
            param($m)
            return (' ' * $m.Value.Length)
        })
}

$rules = @(
    @{ Name = 'writes the player rigidbody velocity'; Pattern = '\.\s*(linearVelocity|velocity)\s*(=(?!=)|\+=|-=)' },
    @{ Name = 'applies a force/impulse to the player'; Pattern = '\.(AddForce|AddForceAtPosition|AddRelativeForce|AddTorque|MovePosition|MoveRotation|SetVelocity)\s*\(' }
)

$files = Get-ChildItem -Path $ProjectDir -Recurse -Filter '*.cs' -File |
    Where-Object { $skipDirNames -notcontains $_.Directory.Name -and $_.FullName -notmatch '[\\/](bin|obj|scratch)[\\/]' } |
    Sort-Object FullName

$violations = New-Object System.Collections.Generic.List[string]

foreach ($file in $files) {
    $code = Remove-Comments (Get-Content -LiteralPath $file.FullName -Raw)
    $relative = $file.FullName.Substring($ProjectDir.TrimEnd('\', '/').Length).TrimStart('\', '/')

    foreach ($rule in $rules) {
        foreach ($match in [regex]::Matches($code, $rule.Pattern)) {
            $line = 1
            for ($i = 0; $i -lt $match.Index; $i++) {
                if ($code[$i] -eq "`n") { $line++ }
            }
            $snippet = ($code.Substring($match.Index, [Math]::Min(70, $code.Length - $match.Index)) -replace '\s+', ' ').Trim()
            $violations.Add(("{0}({1}): {2} -> {3}" -f $relative, $line, $rule.Name, $snippet))
        }
    }
}

if ($violations.Count -gt 0) {
    Write-Host ''
    Write-Host 'NATURAL MOTION CHECK FAILED' -ForegroundColor Red
    Write-Host 'This project never moves the player. See NaturalMotion.cs.' -ForegroundColor Red
    Write-Host 'Drive the hands; let Gorilla Tag''s own contact solver push the body.' -ForegroundColor Red
    Write-Host ''
    foreach ($v in $violations) {
        Write-Host "  $v"
    }
    Write-Host ''
    exit 1
}

Write-Host "Natural motion check OK: $($files.Count) source files, no body force applied without contact."
exit 0

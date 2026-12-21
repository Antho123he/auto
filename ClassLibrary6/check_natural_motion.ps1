# check_natural_motion.ps1
#
# Reject body writers everywhere except the one explicitly authorized branch
# assist method. Its current-native-contact, tracking, activation, latch and
# branch-classification gate is audited below and in compiled regression tests.
# No wildcard/file-wide exemption: a second writer in that method also fails.
# Ground/walls, proximity launches and airborne/repeated thrust stay forbidden.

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

if (@($files | Where-Object Name -eq 'ContactLocomotion.cs').Count -ne 1) {
    throw 'Exactly one production ContactLocomotion.cs must be scanned; an empty/ignored directory is not a passing audit.'
}
$violations = New-Object System.Collections.Generic.List[string]

foreach ($file in $files) {
    # PC test harness (F9, off by default). Deliberately exempt; see DesktopControl.cs.
    if ($file.Name -eq 'DesktopControl.cs') { continue }
    $code = Remove-Comments (Get-Content -LiteralPath $file.FullName -Raw)
    $relative = $file.FullName.Substring($ProjectDir.TrimEnd('\', '/').Length).TrimStart('\', '/')

    if ($file.Name -eq 'ContactLocomotion.cs') {
        $start = [regex]::Matches($code, 'private static bool TryApplyBranchContactAssist\(\)\s*\{')
        if ($start.Count -ne 1) { throw 'Exactly one audited branch-assist method is required.' }
        $open = $code.IndexOf('{', $start[0].Index)
        $depth = 1; $end = $open + 1
        while ($depth -gt 0 -and $end -lt $code.Length) {
            if ($code[$end] -eq '{') { $depth++ }
            if ($code[$end] -eq '}') { $depth-- }
            $end++
        }
        if ($depth -ne 0) { throw 'Unbalanced audited method.' }
        $method = $code.Substring($open, $end - $open)
        foreach ($gate in @('branchAssistLatch.Observe', '!active || !enableBranches || !enableBranchAssist || !branchAssistLatch.Armed',
            'surface.enabled && surface.gameObject.activeInHierarchy', 'IsBranchSurface(surface, hand.lastHitInfo.point, scale)',
            'IsBranchAssistTracked(right)',
            'ContactStroke.TryBranchAssistVelocity', 'hand.isColliding, wood, branchAssistLatch.Armed',
            'GetHandReach(right, scale) + PalmRadius(scale)', 'body.isKinematic', 'player.disableMovement', 'Time.timeScale <= 0f', 'BeginAssistedBranchRelease',
            'branchAssistLatch.Consume(Time.unscaledTime)')) {
            if (!$method.Contains($gate)) { throw "Audited assist missing required gate: $gate" }
        }
        $writer = [regex]::Matches($method, '\bbody\.linearVelocity = assisted;')
        if ($writer.Count -ne 1) { throw 'Exactly one gated branch-assist assignment is required.' }
        # Blank only that specific assignment; every remaining writer is rejected.
        $offset = $open + $writer[0].Index
        $code = $code.Remove($offset, $writer[0].Length).Insert($offset, (' ' * $writer[0].Length))
    }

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
    Write-Host 'Only the audited one-shot native branch-contact assist may write velocity.' -ForegroundColor Red
    Write-Host 'Other body writers, repeated thrust, and bypassed contact gates are forbidden.' -ForegroundColor Red
    Write-Host ''
    foreach ($v in $violations) {
        Write-Host "  $v"
    }
    Write-Host ''
    exit 1
}

Write-Host "Natural motion check OK: $($files.Count) source files; only the audited native branch-contact assist writer is permitted."
exit 0

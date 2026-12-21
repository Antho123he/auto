$ErrorActionPreference = 'Stop'
$project = Split-Path $PSScriptRoot -Parent
# Outside scratch, which the production scanner intentionally ignores.
$fixture = Join-Path (Split-Path $project -Parent) ('assist_guard_fixture_' + [Guid]::NewGuid().ToString('N'))
[void](New-Item -ItemType Directory -Path $fixture)
$guard = Join-Path $project 'check_natural_motion.ps1'
$path = Join-Path $fixture 'ContactLocomotion.cs'
$original = Get-Content (Join-Path $project 'ContactLocomotion.cs') -Raw
$script:cases = 0
function Check([string] $label, [string] $code, [bool] $pass, [string] $extra = '') {
    Set-Content -LiteralPath $path -Value $code -Encoding UTF8
    $other = Join-Path $fixture 'Unexpected.cs'
    if ($extra) { Set-Content $other $extra -Encoding UTF8 }
    elseif (Test-Path $other) { Remove-Item $other }
    $log = Join-Path $fixture 'last-check.log'
    $proc = Start-Process powershell -ArgumentList @('-NoProfile','-ExecutionPolicy','Bypass','-File',('"'+$guard+'"'),'-ProjectDir',('"'+$fixture+'"')) -Wait -PassThru -NoNewWindow -RedirectStandardOutput $log -RedirectStandardError ($log+'.err')
    $exitCode = $proc.ExitCode
    $output = (Get-Content $log -Raw) + (Get-Content ($log+'.err') -Raw)
    if (($exitCode -eq 0) -ne $pass) { throw "$label unexpected exit $exitCode : $output" }
    $script:cases++
    Write-Host "$label : expected result confirmed"
}
Check 'audited writer accepted' $original $true
Check 'airborne contact bypass rejected' ($original.Replace('hand.isColliding, wood, branchAssistLatch.Armed','true, wood, branchAssistLatch.Armed')) $false
Check 'tracking bypass rejected' ($original.Replace('IsBranchAssistTracked(right)','true')) $false
Check 'second identical writer rejected' ($original.Replace('body.linearVelocity = assisted;','body.linearVelocity = assisted; body.linearVelocity = assisted;')) $false
Check 'extra additive force rejected' ($original.Replace('body.linearVelocity = assisted;','body.linearVelocity = assisted; body.AddForce(assisted);')) $false
Check 'new file body writer rejected' $original $false 'class Unexpected { void Push() { rb.velocity = gaze * 7; } }'
Check 'writer moved to another method rejected' ($original.Replace('body.linearVelocity = assisted;','body.linearVelocity = assisted;') + "`nclass Other { void Push() { rb.linearVelocity = launch; } }") $false
Check 'assignment in comment is not an exemption' ($original.Replace('body.linearVelocity = assisted;',"// body.linearVelocity = assisted;")) $false
Check 'activation bypass rejected' ($original.Replace('!active || !enableBranches || !enableBranchAssist || !branchAssistLatch.Armed','!enableBranches || !enableBranchAssist || !branchAssistLatch.Armed')) $false
Write-Host "Branch assist guard: $script:cases adversarial cases passed; fixture: $fixture"

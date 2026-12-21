[CmdletBinding()]
param([string] $BuildDir = '')
$ErrorActionPreference = 'Stop'
if (!$BuildDir) { $BuildDir = Join-Path $PSScriptRoot 'bin\Release\net472' }
$BuildDir = (Resolve-Path $BuildDir).Path
foreach ($name in @('UnityEngine.SharedInternalsModule.dll','UnityEngine.CoreModule.dll','Newtonsoft.Json.dll','vynscastingmod.dll','Mono.Cecil.dll')) {
    [void][Reflection.Assembly]::LoadFrom((Join-Path $BuildDir $name))
}
$script:checks = 0
function Assert([bool] $Condition, [string] $Message) {
    if (!$Condition) { throw "Recorder regression failed: $Message" }
    $script:checks++
}
$root = Join-Path $PSScriptRoot ('scratch\recorder_fixture_' + [Guid]::NewGuid().ToString('N'))
[void](New-Item -ItemType Directory -Path $root)
function Vector([single] $x, [single] $y, [single] $z) { [StupidTemplate.Patches.DiagnosticVector]::new($x,$y,$z) }
function Frame([single] $Time, [bool] $Active = $true) {
    $s = [StupidTemplate.Patches.LocomotionSnapshot]::new()
    $s.time=$Time; $s.dt=1.0/90; $s.frame=[int]($Time*90); $s.scale=1; $s.active=$Active
    $s.mode='branch_flight'; $s.state='fixture flight'; $s.notice='fixture'; $s.scene='synthetic-plane'
    $s.head=Vector 0 5 $Time; $s.gaze=Vector 0 0 1; $s.intent=Vector 0 0 1
    $s.motion=Vector 0 0 3; $s.contactMotion=Vector 0 0 3
    $h=[StupidTemplate.Patches.DiagnosticHand]::new(); $h.surface='bark'; $h.material='wood'; $h.reach=0.95; $h.reachMargin=0.2
    $h.commandValid=$true; $h.consumed=$true; $h.requested=Vector 0 4.8 1; $h.command=$h.requested; $h.applied=$h.requested
    $s.left=$h; $s.right=$h
    return $s
}
function WaitIdle($Recorder) { Assert ($Recorder.WaitForIdle(10000)) 'background writer drains within bounded wait' }
function StopRecorder($Recorder,[single]$Time) { $Recorder.EndSession('test_finished',$Time); WaitIdle $Recorder; $Recorder.Dispose() }

$rec = [StupidTemplate.Patches.LocomotionRecorder]::new((Join-Path $root 'backwards'),'fixture-build')
try {
    $rec.Capture((Frame 0 $false)); $rec.Mark('no frames')
    Assert ($rec.BufferedFrames -eq 0 -and !(Test-Path (Join-Path $root 'backwards'))) 'idle use records nothing and performs no disk creation'
    for ($i=0; $i -lt 180; $i++) { $rec.Capture((Frame ($i/90.0))) }
    $s=Frame 2; $s.motion=Vector 0 0 -4; $h=$s.left; $h.contact=$true; $h.previousContact=$true; $h.collider=17
    $h.trackingSupport=$true; $h.trackingOffset=Vector -0.02 -0.07 0.04; $s.left=$h
    $rec.Capture($s)
    for ($i=181; $i -le 280; $i++) { $rec.Capture((Frame ($i/90.0))) }
    WaitIdle $rec
    $report=$rec.LatestReport
    Assert ($report -match 'suspected_backwards_launch') 'stable-heading abrupt backward motion produces incident report'
    Assert ($report -match '(?m)^t=2\.000 .*events=suspected_backwards_launch') 'exact trigger frame survives report downsampling'
    Assert ($report -match 'NOT proven causes' -and $report -match 'No accounts') 'report states uncertainty and local privacy scope'
    $times=@([regex]::Matches($report,'(?m)^t=([0-9.]+)') | ForEach-Object {[double]$_.Groups[1].Value})
    Assert ($times[0] -lt 1 -and $times[-1] -ge 3) 'backwards incident contains pre-trigger and one second post-trigger context'
    Assert ($report -match 'requested=' -and $report -match 'guarded=' -and $report -match 'applied=' -and $report -match 'margin=') 'pasteable report exposes requested/guarded/applied hand poses and reach'
    Assert ($report -match 'trackingSupport=True rigFollowOffset=\(-0.020,-0.070,0.040\)') 'report distinguishes native rig-follow compensation from deliberate hand stroke'
    Assert ($report -match 'fixture-build' -and $report -match 'session=') 'report includes exact build and session identifiers'
    Assert ((Get-Content $rec.LatestReportPath -Raw) -eq $report) 'clipboard text equals actual saved incident bytes decoded as text'
    Assert ((Get-Content (Join-Path $rec.DirectoryPath 'latest-report.txt') -Raw) -eq $report) 'easy-to-find latest report matches saved incident'
    Assert ($report.Length -le [StupidTemplate.Patches.LocomotionRecorder]::ReportCharacterLimit) 'report stays under paste size cap'
    $trace=@(Get-Content (Join-Path $rec.DirectoryPath 'trace.jsonl') | ForEach-Object { $_ | ConvertFrom-Json })
    $frames=@($trace | Where-Object kind -eq 'frame')
    Assert ($frames.Count -gt 20 -and $frames.Count -lt 150) 'routine trace samples about twenty Hz instead of serializing every headset frame'
    Assert (@($frames | Where-Object { $_.schema -ne 1 -or $_.build -ne 'fixture-build' }).Count -eq 0) 'all structured frames carry schema and build'
    Assert (@($frames | Where-Object { $_.frame.events -match 'suspected_backwards_launch' }).Count -gt 0) 'trigger frame is forced into structured trace even between sample ticks'
    Assert (@($frames | Where-Object { $_.frame.left.trackingSupport -and $_.frame.left.trackingOffset.y -lt -0.06 }).Count -gt 0) 'structured trace preserves support tracking ownership and offset'
    Assert ($frames[0].frame.left.reach -eq 0.95 -and $null -ne $frames[0].frame.plan -and $null -ne $frames[0].frame.left.command) 'structured trace includes hands, reach and catch plan'
    for ($i=281; $i -lt 390; $i++) { $rec.Capture((Frame ($i/90.0) $false)) }
    WaitIdle $rec
    Assert (!$rec.NeedsCapture -and $rec.LatestReport -match 'activation_tail_complete') 'release captures bounded one-second tail then saves session report'
    Assert ($rec.LatestReport -match 'suspected_backwards_launch@') 'session summary keeps prior event names even if they preceded the final timeline'
    $before=$rec.BufferedFrames; $rec.Capture((Frame 20 $false))
    Assert ($before -eq $rec.BufferedFrames) 'no idle frames after release tail'
    Assert ($rec.FailedWrites -eq 0) 'healthy directory has no hidden write errors'
} finally { $rec.Dispose() }

# Heuristic fixtures: symptoms, no claim of Unity success/failure.
foreach ($scenario in @('stall','climb','fall','ground-fall','miss','deadline','sideways','blocked','long-frame','exception','manual','gaze-turn')) {
    $rec=[StupidTemplate.Patches.LocomotionRecorder]::new((Join-Path $root $scenario),'fixture-build')
    try {
        for ($i=0; $i -le 230; $i++) {
            $s=Frame ($i/90.0)
            $h=$s.left; $plan=$s.plan
            if ($scenario -in @('stall','climb','fall','ground-fall')) {
                $h.contact=$true; $h.previousContact=$true; $h.collider=21; $h.wood=$true
                $s.contactMotion=Vector 0 0 0; $s.head=Vector 0 5 0
            }
            switch ($scenario) {
                'stall' { $s.stroke=$true }
                'climb' { $s.climbing=$true; $s.mode='double_wall'; $s.intent=Vector 0 1 0 }
                'fall' { if ($i -ge 90) { $h.contact=$false; $h.previousContact=$false; $s.motion=Vector 0 -4 2; $s.head=Vector 0 (5-($i-90)/45.0) 0 } }
                'ground-fall' { if ($i -ge 90) { $h.contact=$false; $h.previousContact=$false; $s.head=Vector 0 3 0; $s.groundNear=$true; $s.groundDistance=0.9 } }
                'deadline' { $plan.planned=$true; $plan.deadlineRemaining=-0.1 }
                'sideways' { if ($i -eq 90) { $h.contact=$true; $s.motion=Vector 5 0 0 } }
                'miss' { $plan.planned=($i -lt 90); $plan.deadlineRemaining=1 }
                'blocked' { if ($i -eq 90) { $h.placementBlocked=$true; $s.blocked=1 } }
                'long-frame' { if ($i -eq 90) { $s.dt=0.08 } }
                'gaze-turn' { if ($i -ge 90) { $s.intent=Vector 0 0 -1; $s.gaze=Vector 0 0 -1; $s.motion=Vector 0 0 -4 } }
            }
            $s.left=$h; $s.plan=$plan # PowerShell nested value-type property writes modify a copy.
            $rec.Capture($s)
            if ($i -eq 90 -and $scenario -eq 'exception') { $rec.RecordException('FixtureException | Mod.Method') }
            if ($i -eq 90 -and $scenario -eq 'manual') { $rec.Mark("user mark`nwith control chars") }
        }
        WaitIdle $rec
        $expect=@{'stall'='commanded_contact_stall';'climb'='scaling_no_height_gain';'fall'='suspected_fall_after_support_loss';'ground-fall'='ground_after_elevated_support';'deadline'='catch_deadline_overrun';'sideways'='suspected_sideways_impulse';'miss'='catch_plan_lost_without_contact';'blocked'='safety_guard_replaced_command';'long-frame'='long_frame_over_50ms';'exception'='locomotion_exception';'manual'='manual: user mark with control chars'}
        if ($scenario -eq 'gaze-turn') { Assert ($rec.LatestReport -notmatch 'suspected_backwards_launch') 'intentional gaze reversal does not trigger backwards launch heuristic' }
        else { Assert ($rec.LatestReport -match [regex]::Escape($expect[$scenario])) "real saved report flags $scenario fixture" }
        StopRecorder $rec 2.6
    } finally { $rec.Dispose() }
}

$rec=[StupidTemplate.Patches.LocomotionRecorder]::new((Join-Path $root 'early-exception'),'fixture-build')
try {
    $rec.RecordException('FixtureException | BeforeFirstFrame'); WaitIdle $rec
    Assert ($rec.LatestReport -match 'before-first-frame' -and $rec.LatestReport -match 'BeforeFirstFrame') 'first-activation exceptions save even without successful solver frames'
} finally { $rec.Dispose() }
# JSON escaping, ring cap, file rotation and retention use real writer/file interfaces.
$rec=[StupidTemplate.Patches.LocomotionRecorder]::new((Join-Path $root 'limits'),'fixture-build',16384,3)
try {
    for ($i=0; $i -lt 1200; $i++) {
        $s=Frame ($i/90.0); $s.state="state`nwith line break and `"quote`""; $h=$s.left; $h.surface=('bark'+('x'*300)); $s.left=$h;
        $rec.Capture($s)
        if ($i % 45 -eq 0) { WaitIdle $rec }
    }
    Assert ($rec.BufferedFrames -eq 1024) 'per-frame in-memory history is capped at 1024'
    for ($i=0; $i -lt 8; $i++) { $rec.Mark("manual-$i"); WaitIdle $rec }
    $files=@(Get-ChildItem $rec.DirectoryPath -Filter 'trace*.jsonl')
    Assert ($files.Count -eq 3) 'trace rotation retains exactly current and two previous parts'
    foreach ($file in $files) {
        Assert ($file.Length -le 16384) 'trace part obeys configured byte cap'
        foreach ($line in Get-Content $file.FullName) { $json=$line | ConvertFrom-Json; Assert ($json.schema -eq 1) 'each rotated line is parseable independent JSON with version' }
    }
    Assert (@(Get-ChildItem $rec.DirectoryPath -Filter 'incident-*.txt').Count -eq 3) 'incident retention prunes only excess generated reports'
    Assert ($rec.LatestReport -notmatch "state`nwith") 'user-controlled surface/state strings cannot forge multiline report headers'
    Assert ($rec.LatestReport -match 'manual-7') 'latest manual save is newest report'
    Assert ($rec.FailedWrites -eq 0) 'rotation and retention do not produce writer failures'
} finally { $rec.Dispose() }

# Even extreme surface/state names must not crop the trigger or final post-event frame.
$rec=[StupidTemplate.Patches.LocomotionRecorder]::new((Join-Path $root 'large-report'),'fixture-build')
try {
    for ($i=0; $i -lt 700; $i++) {
        $s=Frame ($i/120.0); $s.state='s'*400; $s.notice='n'*400
        $h=$s.left; $h.surface='b'*400; $h.material='m'*400; $h.contact=($i%2 -eq 0); $h.collider=$i
        $s.left=$h; $s.right=$h
        if ($i -eq 360) { $s.motion=Vector 0 0 -4 }
        $rec.Capture($s)
        if ($i%80 -eq 0) { WaitIdle $rec }
    }
    $rec.Mark('worst-case report'); WaitIdle $rec
    Assert ($rec.LatestReport.Length -le [StupidTemplate.Patches.LocomotionRecorder]::ReportCharacterLimit) 'long names and rapidly switching contacts obey paste cap'
    Assert ($rec.LatestReport -match '(?m)^t=3\.000 .*events=suspected_backwards_launch') 'size limiting preserves essential trigger'
    Assert ($rec.LatestReport -match '(?m)^t=5\.825 ') 'size limiting preserves post-event tail rather than cropping end'
} finally { $rec.Dispose() }
$blocked=Join-Path $root 'not-a-directory'; [IO.File]::WriteAllText($blocked,'fixture')
$rec=[StupidTemplate.Patches.LocomotionRecorder]::new($blocked,'fixture-build')
try {
    $rec.Capture((Frame 0)); $rec.Mark('save with unwritable destination'); WaitIdle $rec
    Assert ($rec.FailedWrites -gt 0 -and $rec.Status -match 'I/O ERROR') 'writer failures are surfaced instead of silently claiming save'
    Assert ($rec.LatestReport -match 'manual: save with unwritable destination') 'clipboard report survives an unwritable log directory'
} finally { $rec.Dispose() }

# Compile a tight caller so timings exclude PowerShell reflection/boxing costs.
$benchmark=@'
using System;
using System.Diagnostics;
using StupidTemplate.Patches;
public static class RecorderBenchmark {
    public static string Run(string directory) {
        var recorder = new LocomotionRecorder(directory, "benchmark", 16384, 1);
        var sample = new LocomotionSnapshot { active=true, scale=1, dt=1f/120f, mode="branch_flight", state="benchmark", notice="none",
            gaze=new DiagnosticVector(0,0,1), intent=new DiagnosticVector(0,0,1), motion=new DiagnosticVector(0,1,3), contactMotion=new DiagnosticVector(0,1,3) };
        var watch = Stopwatch.StartNew();
        for (int i=0;i<20000;i++) { sample.time=i/120f; recorder.Capture(sample); }
        watch.Stop();
        bool drained=recorder.WaitForIdle(10000);
        string result="Capture benchmark (synthetic DTOs; excludes Unity sampling): "+watch.Elapsed.TotalMilliseconds.ToString("F2")+" ms / 20000 frames; "+(watch.Elapsed.TotalMilliseconds/20000).ToString("F4")+" ms/frame; droppedJobs="+recorder.DroppedJobs+" drained="+drained;
        if (!drained || recorder.BufferedFrames!=1024) throw new Exception("Benchmark bounds/drain failure");
        recorder.Dispose(); return result;
    }
    public static string Paced(string directory) {
        var recorder = new LocomotionRecorder(directory, "paced", 16384, 2);
        var sample = new LocomotionSnapshot { active=true, scale=1, dt=1f/120f, mode="wall", state="paced climbing", notice="none" };
        double total=0, max=0; var clock=Stopwatch.StartNew();
        for (int i=0;i<240;i++) {
            sample.time=i/120f;
            var start=Stopwatch.GetTimestamp(); recorder.Capture(sample);
            double cost=(Stopwatch.GetTimestamp()-start)*1000.0/Stopwatch.Frequency; total+=cost; max=Math.Max(max,cost);
            double wait=(i+1)*1000.0/120-clock.Elapsed.TotalMilliseconds;
            if (wait>=1) System.Threading.Thread.Sleep((int)wait);
        }
        recorder.Mark("paced snapshot");
        if (!recorder.WaitForIdle(10000) || recorder.DroppedJobs!=0 || recorder.FailedWrites!=0) throw new Exception("Paced writer cannot keep up");
        string result="Paced 120Hz / 240-frame DTO capture: mean="+(total/240).ToString("F4")+" ms, max="+max.ToString("F4")+" ms; report worker="+recorder.LastReportMilliseconds.ToString("F2")+" ms; droppedJobs=0 (excludes Unity sampling).";
        recorder.Dispose(); return result;
    }
}
'@
Add-Type -TypeDefinition $benchmark -ReferencedAssemblies (Join-Path $BuildDir 'vynscastingmod.dll')
Write-Host ([RecorderBenchmark]::Run((Join-Path $root 'benchmark')))
Write-Host ([RecorderBenchmark]::Paced((Join-Path $root 'paced')))

$asm=[Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $BuildDir 'vynscastingmod.dll'))
try {
    $type=$asm.MainModule.GetType('StupidTemplate.Patches.HarmonyPatches')
    $menu=$asm.MainModule.GetType('StupidTemplate.Patches.Menu')
    function Calls($Type,[string]$Name) { (($Type.Methods | Where-Object Name -eq $Name).Body.Instructions | Where-Object {$_.OpCode.Name -match '^call'} | ForEach-Object {$_.Operand.ToString()}) -join "`n" }
    Assert ((Calls $type 'OnEnable') -match 'InitializeLocomotionDiagnostics' -and (Calls $type 'OnDisable') -match 'StopLocomotionDiagnostics') 'recorder lifecycle is wired into delivered plugin'
    Assert ((Calls $type 'ObserveContactResult') -match 'CaptureLocomotionDiagnostics') 'post-solver native outcome feeds recorder'
    Assert ((Calls $type 'BeginHandCommandFrame') -match 'BeginDiagnosticCommands') 'command diagnostics reset per solver frame'
    Assert ((Calls $type 'SetHandPlacement') -match 'NoteDiagnosticPlacement' -and (Calls $type 'ApplySolverHandCommand') -match 'NoteDiagnosticConsumption') 'requested and consumption-time poses are captured by delivered hand interfaces'
    Assert ((Calls $menu 'BeforeLocomotion') -match 'RecordLocomotionException') 'controller exceptions are captured before movement-state reset'
    Assert ((Calls $type 'DrawGuiWindow') -match 'DrawLocomotionDiagnostics' -and (Calls $type 'Update') -match 'SaveLocomotionReport') 'GUI and F8 manual export reach production recorder'
    Assert ((Calls $type 'DrawLocomotionDiagnostics') -match 'set_systemCopyBuffer') 'copy button uses actual report text on system clipboard'
    Assert ((Calls $type 'SnapshotHand') -match 'IsPlayerCollider') 'other player collider names are filtered from diagnostics'
    $recorderType=$asm.MainModule.GetType('StupidTemplate.Patches.LocomotionRecorder')
    Assert ((Calls $recorderType 'Capture') -notmatch 'System.IO|JsonConvert|StreamWriter') 'frame capture never serializes or writes files on main thread'
    Assert ((Calls $type 'ObserveContactResult') -match 'SampleMovementOverlay') 'overlay samples resolved movement independently of recorder capture'
    Assert ((Calls $type 'SampleMovementOverlay') -match 'OverlayHand' -and (Calls $type 'SampleMovementOverlay') -match 'MovementOverlayStatus::Classify') 'production overlay uses measured palms and tested classification'
    Assert ((Calls $type 'OverlayHand') -match 'GetHandReach' -and (Calls $type 'OverlayHand') -match 'GetLastPosition') 'reach evidence comes from actual resolved palm and arm limit'
    Assert ((Calls $type 'OnGUI') -match 'DrawMovementOverlay' -and (Calls $type 'LateUpdate') -match 'UpdateMovementOverlay') 'desktop and stereo-world rendering are wired into plugin lifecycle'
    Assert ((Calls $type 'DrawLocomotionDiagnostics') -match 'SetMovementOverlayEnabled' -and (Calls $type 'Update') -match 'SetMovementOverlayEnabled') 'General toggle and F7 reach the same overlay control'
    Assert ((Calls $type 'StopLocomotionDiagnostics') -match 'DestroyMovementOverlay' -and (Calls $type 'ResetContactStrokes') -match 'ResetMovementOverlaySignals') 'disable and activation release destroy/hide visuals and clear old observations'
    Assert ((Calls $type 'UpdateCommittedCatch') -match 'NoteMovementCatchMiss' -and (Calls $type 'BeginBranchStroke') -notmatch 'NoteMovementCatchMiss') 'catch failure observation belongs to deadline expiry, not infeasible planning'
    Assert ((Calls $type 'BeginBranchStroke') -match 'NoteMovementGeometry' -and (Calls $type 'TryBeginBranchWrap') -match 'NoteMovementGeometry' -and (Calls $type 'ProbeWallObstacle') -match 'NoteMovementGeometry') 'branch planning, wrap and wall failure paths emit explicit route observations'
    foreach ($method in @('SampleMovementOverlay','OverlayHand','UpdateMovementOverlay','DrawMovementOverlay','NoteMovementGeometry','NoteMovementCatchMiss')) {
        Assert ((Calls $type $method) -notmatch '::(SetHandPlacement|AutoBranch|TryPlanBranchCatch|Raycast|SphereCast|AddForce|MovePosition|Capture)\(') 'overlay does not drive hands, scan new geometry, move the body or write recorder samples'
    }
    $sampleOperands=(($type.Methods | Where-Object Name -eq 'SampleMovementOverlay').Body.Instructions | Where-Object Operand | ForEach-Object {$_.Operand.ToString()}) -join "`n"
    Assert ($sampleOperands -notmatch '::diagnosticsEnabled|::failureRecorder') 'overlay works with recorder disabled or unavailable'
    $renderOperands=(($type.Methods | Where-Object Name -eq 'UpdateMovementOverlay').Body.Instructions | Where-Object Operand | ForEach-Object {$_.Operand.ToString()}) -join "`n"
    Assert ($renderOperands -match 'TMPro.TextMeshPro' -and $renderOperands -notmatch 'UnityEngine.Collider|UnityEngine.Rigidbody') 'headset text has no collision or movement components'

    foreach ($scale in @(0.5,1,2)) {
        foreach ($hz in @(72,90,120)) {
            foreach ($leftNear in @($false,$true)) {
                foreach ($rightNear in @($false,$true)) {
                    $left=[StupidTemplate.Patches.DiagnosticHand]::new(); $left.reach=0.95*$scale; $left.contact=$true
                    $left.reachMargin=$(if($leftNear){0.02*$scale}else{0.2*$scale})
                    $right=[StupidTemplate.Patches.DiagnosticHand]::new(); $right.reach=0.95*$scale; $right.commandValid=$true
                    $right.reachMargin=$(if($rightNear){-0.01*$scale}else{0.2*$scale})
                    foreach ($geometry in @($false,$true)) {
                        foreach ($miss in @($false,$true)) {
                            $s=[StupidTemplate.Patches.MovementOverlayStatus]::Classify($true,10,$scale,$left,$right,$(if($geometry){10.65}else{9}),$(if($miss){13}else{9}))
                            Assert ($s.geometry -eq $geometry -and $s.catchMiss -eq $miss -and $s.leftExhausted -eq $leftNear -and $s.rightExhausted -eq $rightNear) 'geometry, catch and each arm remain independently visible at every scale/refresh'
                            $text=$s.Format('fixture','no clear route','released catch deadline expired',$false,$false,$false,$false)
                            Assert ($text.Contains('Geometry:') -and $text.Contains('Arm reach:') -and $text.Contains('Branch catch:')) 'every status includes all three independent diagnostic rows'
                            Assert ($text.Contains('UNREACHABLE') -eq $geometry -and $text.Contains('FAILED') -eq $miss -and $text.Contains('EXHAUSTED') -eq ($leftNear -or $rightNear)) 'user-visible labels exactly reflect the classified evidence'
                            $idle=[StupidTemplate.Patches.MovementOverlayStatus]::Classify($false,10,$scale,$left,$right,11,13)
                            Assert (!$idle.geometry -and !$idle.catchMiss -and !$idle.leftExhausted -and !$idle.rightExhausted) 'B release clears actionable labels even when a recent event exists'
                        }
                    }
                }
            }
            $clear=[StupidTemplate.Patches.DiagnosticHand]::new()
            $before=[StupidTemplate.Patches.MovementOverlayStatus]::Classify($true,(13-1.0/$hz),$scale,$clear,$clear,9,13)
            $expired=[StupidTemplate.Patches.MovementOverlayStatus]::Classify($true,13,$scale,$clear,$clear,9,13)
            Assert ($before.catchMiss -and !$expired.catchMiss) 'recent failed catch expires at the exact unscaled deadline'
        }
    }
    foreach ($margin in @([single]::NaN,[single]::PositiveInfinity,[single]::NegativeInfinity)) {
        $hand=[StupidTemplate.Patches.DiagnosticHand]::new(); $hand.reach=0.95; $hand.reachMargin=$margin; $hand.contact=$true
        $s=[StupidTemplate.Patches.MovementOverlayStatus]::Classify($true,1,1,$hand,$hand,0,0)
        Assert (!$s.leftExhausted -and !$s.rightExhausted -and $s.Format('fixture','','',$false,$false,$false,$false).Contains('unknown')) 'invalid tracking values never masquerade as measured exhaustion'
    }
    $free=[StupidTemplate.Patches.DiagnosticHand]::new(); $free.reach=0.95; $free.reachMargin=-0.5
    $s=[StupidTemplate.Patches.MovementOverlayStatus]::Classify($true,1,1,$free,$free,0,0)
    Assert (!$s.leftExhausted -and !$s.rightExhausted) 'uncommanded noncontact XR hands cannot claim a controller reach stall'
    foreach ($enabled in @($false,$true)) {
        foreach ($active in @($false,$true)) {
            foreach ($text in @($false,$true)) {
                foreach ($age in @(-1,0,0.1,0.5,0.6,[single]::NaN)) {
                    Assert ([StupidTemplate.Patches.MovementOverlayStatus]::IsVisible($enabled,$active,$age,$text) -eq ($enabled -and $active -and $text -and $age -ge 0 -and $age -le 0.5)) 'hidden/idle/stale overlay cannot keep old diagnostics onscreen'
                }
            }
        }
    }
    $s=[StupidTemplate.Patches.MovementOverlayStatus]::Classify($true,1,1,$free,$free,0,0)
    Assert ($s.Format('Contact stalled/reversed','','',$false,$false,$true,$true) -notmatch 'UNREACHABLE|FAILED|EXHAUSTED') 'generic stalls and rejected commands are not falsely assigned a geometric/catch/reach cause'
    Assert ($s.Format('fixture','','',$true,$false,$false,$false).Contains('planned / not released')) 'planned catch is distinct from actual flight'
    Assert ($s.Format('fixture','','',$true,$true,$false,$false).Contains('in flight / awaiting real contact')) 'in-flight catch is not called failed early'
    $long=$s.Format(('x'*1000)+"`nspoofed row",'', '',$false,$false,$false,$false)
    Assert ($long.Length -lt 650 -and ($long -split "`n").Length -eq 7) 'controller display strings are bounded and cannot inject diagnostic rows'
} finally { $asm.Dispose() }
Write-Host "Local recorder regression OK: $script:checks assertions; reports, JSONL, bounded history/rotation/retention, detector fixtures, I/O failure and compiled hooks verified."
Write-Host "Synthetic fixtures retained at $root"
Write-Host 'No Unity/headset playtest or real clipboard interaction was performed.'

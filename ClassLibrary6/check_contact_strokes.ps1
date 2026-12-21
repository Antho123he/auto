[CmdletBinding()]
param([string] $BuildDir = '')
$ErrorActionPreference = 'Stop'
if (!$BuildDir) { $BuildDir = Join-Path $PSScriptRoot 'bin\Release\net472' }
[void][Reflection.Assembly]::LoadFrom((Join-Path $BuildDir 'UnityEngine.SharedInternalsModule.dll'))
[void][Reflection.Assembly]::LoadFrom((Join-Path $BuildDir 'UnityEngine.CoreModule.dll'))
[void][Reflection.Assembly]::LoadFrom((Join-Path $BuildDir 'vynscastingmod.dll'))
[void][Reflection.Assembly]::LoadFrom((Join-Path $BuildDir 'Mono.Cecil.dll'))
$script:checks = 0
function Assert([bool] $Condition, [string] $Message) {
    if (!$Condition) { throw "Contact regression failed: $Message" }
    $script:checks++
}
function Sample([single] $Cycle) {
    [StupidTemplate.Patches.ContactStroke]::Sample($Cycle, 0.6, 0.18)
}
$pushEnd = [StupidTemplate.Patches.ContactStroke]::PushEnd
$releaseEnd = [StupidTemplate.Patches.ContactStroke]::ReleaseEnd
$recoveryEnd = [StupidTemplate.Patches.ContactStroke]::RecoveryEnd
foreach ($hz in @(72, 90, 120)) {
    $previous = Sample 0
    for ($i = 1; $i -le $hz; $i++) {
        $cycle = [single]($i / $hz)
        $pose = Sample $cycle
        Assert (![single]::IsNaN($pose.x) -and ![single]::IsNaN($pose.y)) "finite pose at $hz Hz"
        if ($cycle -lt $pushEnd) {
            Assert ($pose.x -le $previous.x + 0.00001) 'push travels backward/down, never forward/up'
            Assert ([Math]::Abs($pose.y + 0.008) -lt 0.00001) 'constant shallow real contact, not outward arc'
        }
        if ($cycle -gt $releaseEnd -and $cycle -lt $recoveryEnd) {
            Assert ($pose.y -ge 0.179) 'return stroke stays clear of the wall/ground'
            Assert ($pose.x -ge $previous.x - 0.00001) 'recovery returns forward/up only after release'
        }
        $previous = $pose
    }
}
foreach ($boundary in @($pushEnd, $releaseEnd, $recoveryEnd, 1.0)) {
    $a = Sample ($boundary - 0.00001)
    $b = Sample ($boundary + 0.00001)
    Assert ([Math]::Abs($a.x - $b.x) -lt 0.001 -and [Math]::Abs($a.y - $b.y) -lt 0.001) "continuous phase boundary $boundary"
}
foreach ($speed in @(2, 6, 8.5, 14)) {
    Assert ([StupidTemplate.Patches.ContactStroke]::GroundTravel($speed) -gt 0) 'positive ground stroke'
    Assert ([StupidTemplate.Patches.ContactStroke]::WallTravel($speed) -gt 0) 'positive wall stroke'
}
Assert ([StupidTemplate.Patches.ContactStroke]::GroundTravel(14) -gt [StupidTemplate.Patches.ContactStroke]::GroundTravel(2)) 'ground slider increases hand travel'
Assert ([StupidTemplate.Patches.ContactStroke]::GroundCadence(14) -gt [StupidTemplate.Patches.ContactStroke]::GroundCadence(2)) 'ground slider increases cadence'
Assert ([StupidTemplate.Patches.ContactStroke]::WallTravel(14) -gt [StupidTemplate.Patches.ContactStroke]::WallTravel(2)) 'wall slider increases hand travel'
Assert ([StupidTemplate.Patches.ContactStroke]::WallCadence(14) -gt [StupidTemplate.Patches.ContactStroke]::WallCadence(2)) 'wall slider increases cadence'

# Plane/slope fixtures exercise the compiled sample at each hand X/Z, with no fixed forward Y.
foreach ($degrees in @(-50, -30, 0, 30, 50)) {
    $slope = [Math]::Tan($degrees * [Math]::PI / 180)
    $normal = [UnityEngine.Vector3]::new(0, 1, -$slope).normalized
    for ($i = 0; $i -lt 55; $i++) {
        $pose = Sample ([single]($i / 100))
        $surface = [UnityEngine.Vector3]::new(0, $slope * $pose.x, $pose.x)
        $hand = $surface + $normal * $pose.y
        $signedDistance = [UnityEngine.Vector3]::Dot($hand, $normal)
        Assert ([Math]::Abs($signedDistance + 0.008) -lt 0.0001) "contact follows $degrees degree slope"
    }
}

# Inspect the DELIVERED DLL, not just a duplicate model of production code.
$asm = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $BuildDir 'vynscastingmod.dll'))
$type = $asm.MainModule.Types | Where-Object FullName -eq 'StupidTemplate.Patches.HarmonyPatches'
$menu = $asm.MainModule.Types | Where-Object FullName -eq 'StupidTemplate.Patches.Menu'
function Calls($Type, [string] $Name) {
    $method = $Type.Methods | Where-Object Name -eq $Name
    ($method.Body.Instructions | Where-Object { $_.OpCode.Name -match '^call' } | ForEach-Object { $_.Operand.ToString() }) -join "`n"
}
Assert ((Calls $menu 'BeforeLocomotion') -match 'HarmonyPatches::AutoBranch') 'prefix drives the active locomotion entrypoint'
Assert ((Calls $type 'Update') -notmatch 'HarmonyPatches::AutoBranch') 'no duplicate Update strokes'
Assert ((Calls $type 'AutoBranch') -match 'ExecuteBranchStroke' -and (Calls $type 'AutoBranch') -match 'ExecuteWallStroke') 'active branch and wall paths use repaired strokes'
Assert ((Calls $type 'BuildGroundStrokePose') -match 'TrySamplePracticeGround' -and (Calls $type 'BuildGroundStrokePose') -match 'ContactStroke::Sample') 'ground poses sample current contours and release phase'
Assert ((Calls $type 'CheckPhysicalBranchContact') -notmatch '::(OverlapSphere|SafeClosestPoint|Raycast)\(') 'no underfoot or bounding-box fake branch impact'
Assert ((Calls $type 'ExecuteBranchStroke') -match 'TryVerifiedStrokeStep' -and (Calls $type 'TryVerifiedStrokeStep') -match 'TryProjectContact' -and (Calls $type 'ExecuteBranchStroke') -match 'BranchPushTarget') 'branch stroke verifies bark and shortens at seams without erasing its inward launch step'
Assert ((Calls $type 'BuildWallStrokePose') -match 'TryProjectContact' -and (Calls $type 'BuildWallStrokePose') -match 'WallPush(Into)?Candidate') 'wall push stays mesh verified and uses resolved-palm counter-motion'
Assert ((Calls $type 'BuildWallStrokePose') -match 'GetLastPosition') 'wall counter-motion starts from native resolved contact'
Assert ((Calls $type 'BuildWallStrokePose') -match 'WallPushTarget' -and (Calls $type 'BuildWallStrokePose') -match 'WallReleaseTarget') 'production wall targets use minimal compression and release before reset'
Assert ((Calls $type 'BuildWallStrokePose') -match 'ReleaseWallHand') 'failed wall projection or reach clears stale controller placement'
Assert ((Calls $type 'ExecuteWallStroke') -match 'ScalingDirection' -and (Calls $type 'ExecuteDoubleWallStroke') -match 'ScalingDirection') 'single and double walls share stable vertical scaling intent'
Assert ((Calls $type 'AutoBranch') -match 'IsDoubleWallCorridor') 'double-wall selection verifies corridor geometry, not just two hand contacts'
Assert ((Calls $type 'BeginBranchStroke') -match 'ShouldDropToBranch' -and (Calls $type 'BeginBranchStroke') -match 'IsCatchWindow' -and (Calls $type 'BeginBranchStroke') -match 'IsFlightCorridorClear') 'downward release requires a sampled lower surface and swept falling catch corridor'
Assert ((Calls $type 'BeginBranchStroke') -match 'TryPlanBranchCatch' -and (Calls $type 'TryPlanBranchCatch') -match 'TryGazeTransferAtTime' -and (Calls $type 'TryPlanBranchCatch') -match 'CatchApproach') 'branch hit-off plans a near-side catch within the real hand envelope'
Assert ((Calls $type 'ExecuteBranchStroke') -match 'IsCatchTimingWindow' -and (Calls $type 'ExecuteBranchStroke') -match 'ShouldReleaseBranch' -and (Calls $type 'ExecuteBranchStroke') -match 'TryCatchCommittedBranch') 'branch release uses observed displacement and delays second contact until release'
Assert ((Calls $menu 'BeforeHandIteration') -match 'ApplySolverHandCommand' -and (Calls $menu 'AfterLocomotion') -match 'ObserveContactResult') 'solver consumption replays world targets and records actual rig travel'
Assert ((Calls $type 'BuildGroundStrokePose') -match 'TrySamplePracticeGround' -and (Calls $type 'BuildGroundStrokePose') -match 'ClampHumanGroundHandEnvelope' -and (Calls $type 'BuildGroundStrokePose') -notmatch 'HumanGroundPushTarget') 'ground run drives the virtual palms onto the sampled ground without needing native controller contact'
Assert ((Calls $type 'ApplySolverHandCommand') -match 'ClampReach' -and (Calls $type 'ApplySolverHandCommand') -match 'ReachLimitedStroke' -and (Calls $type 'ApplySolverHandCommand') -match 'IsSafeContactTarget') 'consumption-time targets preserve stroke direction at native reach and recheck safety'
$solverMethod = $type.Methods | Where-Object Name -eq 'ApplySolverHandCommand'
$solverOperands = ($solverMethod.Body.Instructions | Where-Object Operand | ForEach-Object { $_.Operand.ToString() }) -join "`n"
Assert ($solverOperands -match '::wasColliding') 'last-frame contact remains guarded during the native solver transition'
Assert ((Calls $type 'IsPalmPathClear') -match 'CheckSphere' -and (Calls $type 'IsPalmPathClear') -match 'SphereCast') 'wrap route rejects overlapping start poses and swept obstructions'
Assert ((Calls $type 'UpdateBranchPathVisualizer') -match 'GetCommittedBranchTarget') 'displayed route shares execution target lock'
Assert ((Calls $type 'AutoBranch') -match 'UpdateCommittedCatch') 'airborne movement uses committed catch controller'
$gazeTargetCalls = Calls $type 'GetGazeTargetedBranch'
Assert ($gazeTargetCalls -match 'ContactStroke::IsVerticalTargetCandidate' -and $gazeTargetCalls -match 'ContactStroke::VerticalTargetScore') 'up/down gaze can select nearby branches without exact limb alignment'
$groundTransitionCalls = Calls $type 'AutoBranch'
Assert ($groundTransitionCalls -match 'ContactStroke::ShouldUseGroundStroke' -and $groundTransitionCalls -match 'BeginContactTransition' -and $groundTransitionCalls -match 'ContinueGroundTransition') 'ground movement yields to branch/wall contact transitions'
$wallMethod = $type.Methods | Where-Object Name -eq 'BuildWallStrokePose'
$wallInstructions = ($wallMethod.Body.Instructions | Where-Object Operand | ForEach-Object { $_.Operand.ToString() }) -join "`n"
Assert ($wallInstructions -match 'WallPushIntoCandidate' -and $wallInstructions -match 'lastHitInfo') 'wall stroke pushes tangentially only from confirmed hand contact'
Assert ((Calls $type 'ExecuteDoubleWallStroke') -match 'RunWallContactStroke') 'double-wall scaling uses the resolved contact stroke controller'
Assert ((Calls $type 'RunWallContactStroke') -match 'ShouldSwitchWallHand') 'wall handoff uses a bounded confirmed-contact recovery'
Assert ((Calls $type 'BeginBranchStroke') -notmatch 'ProjectOnPlane') 'no horizontal fixed-vault fallback in the transfer controller'
Assert ((Calls $type 'SetHandPlacement') -match 'IsSafeContactTarget') 'final controller placement enforces safety after reach and smoothing'
Assert ((Calls $type 'AutoBranch') -match 'RefreshBranchIntent' -and (Calls $type 'RefreshBranchIntent') -match 'ShouldRetargetBranch') 'active input can cancel an obsolete branch push before placement'
Assert ((Calls $type 'BeginBranchStroke') -match 'TryCatchCommittedBranch' -and (Calls $type 'BeginBranchStroke') -match 'ReleaseWallHand' -and (Calls $type 'BeginBranchStroke') -match 'HasCommittedBranchContact') 'already reachable handoffs retain support until native destination contact'
Assert ((Calls $type 'TryCatchCommittedBranch') -match 'ReleaseWallHand' -and (Calls $type 'TryCatchCommittedBranch') -match 'GetLastPosition') 'catch releases old tree contact and holds native palm without lateral or normal correction'
Assert ((Calls $type 'AutoBranch') -match 'ContinueBranchWrap' -and (Calls $type 'BeginBranchStroke') -match 'TryBeginBranchWrap') 'active controller owns underside-to-top reach before ordinary transfer planning'
Assert ((Calls $type 'ContinueBranchWrap') -match 'IsTopBranchContact' -and (Calls $type 'ContinueBranchWrap') -match 'StartBranchTopPull' -and (Calls $type 'ContinueBranchWrap') -match 'IsPalmPathClear') 'top pull requires real top collision and collision-checked waypoints'
Assert ((Calls $type 'BuildWallStrokePose') -match 'ReachLimitedStroke' -and (Calls $type 'ExecuteBranchStroke') -match 'ReachLimitedStroke') 'wall and branch counter-motion shortens without radial dragging at reach edge'
Assert ((Calls $type 'TryPlanBranchCatch') -match 'IsDirectedDeparture' -and (Calls $type 'RefreshBranchIntent') -match 'TryPlanBranchCatch') 'contacted branch launch updates toward gaze and rejects sideways plans'
$contactSource = Get-Content (Join-Path $PSScriptRoot 'ContactLocomotion.cs') -Raw
$pluginSource = Get-Content (Join-Path $PSScriptRoot 'Plugin.cs') -Raw
Assert ($contactSource -notmatch '\bhand\.(hitInfo|hitPoint)\b') 'contact feedback reads lastHitInfo written by the installed native solver'
Assert ($contactSource -match 'if \(confirmed\) branchPushElapsed \+= dt' -and $contactSource -match 'if \(colliding\) wallPushElapsed \+= dt') 'stroke clocks advance only on confirmed useful contact'
$placement = $type.Methods | Where-Object Name -eq 'SetHandPlacement'
$fields = ($placement.Body.Instructions | Where-Object { $_.OpCode.Name -eq 'ldfld' } | ForEach-Object { $_.Operand.ToString() }) -join "`n"
Assert ($fields -notmatch '::handFollower') 'visible hands stay collision-resolved'
$source = Get-Content (Join-Path $PSScriptRoot 'Plugin.cs') -Raw
Assert ($source -notmatch 'Branch Surfing|rPos\.y\s*=|lPos\.y\s*=') 'no branch run mode or fixed-height slope overwrite'
# Execute the production transfer planner, target lock, and wall counter-motion.
$gravity = [UnityEngine.Vector3]::new(0, -9.81, 0)
$up = [UnityEngine.Vector3]::new(0, 1, 0)
$origin = [UnityEngine.Vector3]::new(0, 0, 0)
foreach ($destination in @([UnityEngine.Vector3]::new(0,0,2), [UnityEngine.Vector3]::new(0,1,3), [UnityEngine.Vector3]::new(0,-1,2))) {
    $launch = [UnityEngine.Vector3]::new(0,0,0)
    [single] $flight = 0
    $planned = [StupidTemplate.Patches.ContactStroke]::TryPlanTransfer($origin, $destination, $gravity, 7, $up, [ref]$launch, [ref]$flight)
    Assert $planned 'representative top/height/drop transfer is feasible'
    Assert ($launch.magnitude -le 7 -and [UnityEngine.Vector3]::Dot($launch,$up) -ge -0.05) 'native speed cap and supporting normal respected'
    $arrival = [StupidTemplate.Patches.ContactStroke]::PredictPosition($origin,$launch,$gravity,$flight)
    Assert (($arrival-$destination).magnitude -lt 0.001) 'planned ballistic intent reaches the destination in the gravity fixture'
}
$launch = [UnityEngine.Vector3]::new(0,0,0)
[single] $flight = 0
Assert (![StupidTemplate.Patches.ContactStroke]::TryPlanTransfer($origin,[UnityEngine.Vector3]::new(0,8,20),$gravity,7,$up,[ref]$launch,[ref]$flight)) 'impossible gap rejected instead of blind release'
Assert (![StupidTemplate.Patches.ContactStroke]::TryPlanTransfer($origin,[UnityEngine.Vector3]::new(0,2,1),$gravity,7,([UnityEngine.Vector3]::new(0,-1,0)),[ref]$launch,[ref]$flight)) 'underside cannot launch upward through wood'
$locked = [UnityEngine.Vector3]::new(0,1,3)
$proposed = [UnityEngine.Vector3]::new(4,2,0)
Assert ([StupidTemplate.Patches.ContactStroke]::CommittedTarget($locked,$proposed) -eq $locked) 'gaze changes cannot redirect a committed transfer'
Assert ([StupidTemplate.Patches.ContactStroke]::CommittedTarget($origin,$proposed) -eq $proposed) 'unlocked route follows gaze normally'
$upBranch = [UnityEngine.Vector3]::new(0.8,2.2,0.4)
Assert ([StupidTemplate.Patches.ContactStroke]::IsUpwardTargetCandidate($origin,$upBranch,$origin,1)) 'nearby higher branch remains selectable when gaze points up between limbs'
Assert (![StupidTemplate.Patches.ContactStroke]::IsUpwardTargetCandidate($origin,[UnityEngine.Vector3]::new(0,0.1,1),$origin,1)) 'upward fallback rejects same-height branches'
Assert (![StupidTemplate.Patches.ContactStroke]::IsUpwardTargetCandidate($origin,[UnityEngine.Vector3]::new(4,2,0),$origin,1)) 'upward fallback rejects excessive horizontal gaps'
Assert (![StupidTemplate.Patches.ContactStroke]::IsUpwardTargetCandidate($origin,[UnityEngine.Vector3]::new(0,2,0),[UnityEngine.Vector3]::new(0,2,0),1)) 'upward fallback excludes the branch currently touched'
Assert ([StupidTemplate.Patches.ContactStroke]::UpwardTargetScore($origin,[UnityEngine.Vector3]::new(0,2,0)) -lt [StupidTemplate.Patches.ContactStroke]::UpwardTargetScore($origin,[UnityEngine.Vector3]::new(2,1,0))) 'upward fallback prefers a closer, higher branch'
$downBranch = [UnityEngine.Vector3]::new(0.6,-2.0,0.4)
Assert ([StupidTemplate.Patches.ContactStroke]::IsVerticalTargetCandidate($origin,$downBranch,$origin,1,$false)) 'downward gaze selects a nearby lower branch'
Assert (![StupidTemplate.Patches.ContactStroke]::IsVerticalTargetCandidate($origin,[UnityEngine.Vector3]::new(0,2,0),$origin,1,$false)) 'downward gaze does not select an above branch'
foreach ($hz in @(72,90,120)) {
    foreach ($scale in @(0.5,1,2)) {
        $palm = [UnityEngine.Vector3]::new(0,2,0)
        $candidate = [StupidTemplate.Patches.ContactStroke]::WallPushCandidate($palm,$up,7,$scale,(1.0/$hz))
        Assert ($candidate.y -lt $palm.y -and [Math]::Abs($candidate.z-$palm.z) -lt 0.0001) 'wall stroke always goes down without an outward kick'
        Assert ([Math]::Abs(($palm.y-$candidate.y)*$hz/$scale-6.44) -lt 0.001) 'wall counter-motion is frame-rate/scale consistent'
    }
}
# Production inward target must retain the whole launch step after mesh projection.
# This models requested counter-motion, not traction or an actual Unity collision.
foreach ($hz in @(72,90,120)) {
    foreach ($scale in @(0.5,1,2)) {
        foreach ($n in @($up, [UnityEngine.Vector3]::new(0,0,-1), [UnityEngine.Vector3]::new(0,1,-1).normalized)) {
            $surface = [UnityEngine.Vector3]::new(0,2,0)
            $launch = ($n * 4 + [UnityEngine.Vector3]::new(2,0,0)) * $scale
            $radius = [single](0.03*$scale)
            $palm = $surface + $n * [StupidTemplate.Patches.ContactStroke]::PalmStandoff($radius)
            $candidate = [StupidTemplate.Patches.ContactStroke]::BranchPushCandidate($palm,$launch,$n,$scale,(1.0/$hz),0)
            $projected = $candidate - $n * [UnityEngine.Vector3]::Dot(($candidate-$surface),$n)
            $target = [StupidTemplate.Patches.ContactStroke]::BranchPushTarget($palm,$projected,$n,$launch,(1.0/$hz))
            $counterMotion = $palm-$target
            Assert (($counterMotion-$launch*(1.0/$hz)).magnitude -lt 0.00001) 'projected branch target preserves full tangent AND inward launch counter-motion'
            Assert ([UnityEngine.Vector3]::Dot($counterMotion,$n) -gt 0) 'branch contact step supports outward/upward rig intent rather than 12 percent pressure'
        }
        $normal = [UnityEngine.Vector3]::new(0,0,-1)
        $palm = [UnityEngine.Vector3]::new(0,2,0)
        $wall = [StupidTemplate.Patches.ContactStroke]::WallPushIntoCandidate($palm,$normal,$up,7,$scale,(1.0/$hz),0)
        Assert ($wall.y -lt $palm.y -and [Math]::Abs([UnityEngine.Vector3]::Dot(($wall-$palm),$normal)) -lt 0.00001) 'wall mesh probe preserves downward travel without extra pressure'
    }
}
# Scaling target fixtures exercise the exact production helpers after mesh projection.
foreach ($hz in @(72,90,120)) {
    foreach ($scale in @(0.5,1,2)) {
        foreach ($normal in @([UnityEngine.Vector3]::new(0,0,-1),[UnityEngine.Vector3]::new(1,0,0),[UnityEngine.Vector3]::new(1,0.2,0).normalized)) {
            foreach ($gaze in @([UnityEngine.Vector3]::new(0,0.09,1).normalized,[UnityEngine.Vector3]::new(0,0.7,0.7).normalized,[UnityEngine.Vector3]::new(0,-0.7,0.7).normalized)) {
                $travel = [StupidTemplate.Patches.ContactStroke]::ScalingDirection($gaze,$normal)
                Assert ([Math]::Abs([UnityEngine.Vector3]::Dot($travel,$normal)) -lt 0.00001) 'scaling intent remains tangential on walls and leaning trunks'
                if ($gaze.y -gt -0.15) { Assert ($travel.y -gt 0) 'upward intent remains upward while allowing sideways steering' }
                else { Assert ($travel.y -lt -0.85) 'deliberate downward gaze retains downward scaling intent' }
                if ([Math]::Abs([UnityEngine.Vector3]::Dot($gaze,$normal)) -gt 0.9) {
                    Assert ($travel.y -gt 0.85) 'looking directly into a wall retains strong ascent'
                }
                if ($gaze.y -lt 0.1 -and [Math]::Abs([UnityEngine.Vector3]::Dot($gaze,$normal)) -lt 0.05) {
                    Assert ([UnityEngine.Vector3]::Dot($travel,$gaze) -gt 0.8) 'sideways gaze steers along the wall instead of being ignored'
                }
                $radius = [single](0.03*$scale)
                $surface = [UnityEngine.Vector3]::new(0,2,0)
                foreach ($offset in @(0,$radius)) {
                    $resolved = $surface + $normal*$offset
                    $probe = [StupidTemplate.Patches.ContactStroke]::WallPushIntoCandidate($resolved,$normal,$travel,7,$scale,(1.0/$hz),0)
                    $projected = $probe - $normal*[UnityEngine.Vector3]::Dot(($probe-$surface),$normal)
                    $target = [StupidTemplate.Patches.ContactStroke]::WallPushTarget($resolved,$projected,$normal,$radius,$scale)
                    $step = $resolved-$target
                    $wanted = $travel*(6.44*$scale/$hz)
                    $tangent = $step - $normal*[UnityEngine.Vector3]::Dot($step,$normal)
                    Assert (($tangent-$wanted).magnitude -lt 0.00001) 'mesh verified wall target retains the whole climbing counter-stroke'
                    Assert ([Math]::Abs([UnityEngine.Vector3]::Dot($step,$normal)-[StupidTemplate.Patches.ContactStroke]::ContactCompression($radius,$scale)) -lt 0.00001) 'wall cast-entry compression matches the strict radius/scale bound'
                    Assert ([StupidTemplate.Patches.ContactStroke]::IsSafeContactTarget($resolved,$target,$normal,$travel,$true,[StupidTemplate.Patches.ContactStroke]::ContactCompression($radius,$scale))) 'wall target is accepted by the same production guard, not silently refused'
                    $released = [StupidTemplate.Patches.ContactStroke]::WallReleaseTarget($resolved,$normal,0.16*$scale)
                    $releaseDelta = $released-$resolved
                    Assert ([Math]::Abs([UnityEngine.Vector3]::Dot($releaseDelta,$normal)-0.16*$scale) -lt 0.00001) 'resting palm releases outward before any reset'
                    Assert (($releaseDelta-$normal*[UnityEngine.Vector3]::Dot($releaseDelta,$normal)).magnitude -lt 0.00001) 'release has no opposing tangential upstroke while touching'
                }
            }
        }
    }
}
$leftNormal = [UnityEngine.Vector3]::new(1,0,0)
$rightNormal = [UnityEngine.Vector3]::new(-1,0,0)
Assert ([StupidTemplate.Patches.ContactStroke]::IsOpposingWallPair($leftNormal,$rightNormal)) 'real opposing corridor walls enable double-wall mode'
Assert (![StupidTemplate.Patches.ContactStroke]::IsOpposingWallPair($leftNormal,$leftNormal)) 'same-facing surfaces cannot become double walls'
Assert (![StupidTemplate.Patches.ContactStroke]::IsOpposingWallPair($leftNormal,([UnityEngine.Vector3]::new(0,0,1)))) 'perpendicular corner is not an opposing corridor'
Assert (![StupidTemplate.Patches.ContactStroke]::IsOpposingWallPair($up,([UnityEngine.Vector3]::new(0,-1,0)))) 'ground and ceiling are not double walls'
Assert (![StupidTemplate.Patches.ContactStroke]::IsOpposingWallPair($origin,$rightNormal)) 'missing normals cannot authorize double-wall mode'
# Corridor recognition drives the double-wall mode; a too-tight test dropped real coridors into scaling.
Assert ([StupidTemplate.Patches.ContactStroke]::IsDoubleWallCorridor($leftNormal,$rightNormal,1.6,1)) 'facing walls a lobby corridor apart are a double wall'
Assert ([StupidTemplate.Patches.ContactStroke]::IsDoubleWallCorridor($leftNormal,$rightNormal,3.4,1)) 'a wide two-wall corridor is still a double wall instead of single-wall scaling'
Assert (![StupidTemplate.Patches.ContactStroke]::IsDoubleWallCorridor($leftNormal,$leftNormal,1.6,1)) 'two palms on the same wall are not a corridor'
Assert ([StupidTemplate.Patches.ContactStroke]::IsDoubleWallCorridor($leftNormal,([UnityEngine.Vector3]::new(-0.94,0,0.34).normalized),1.6,1)) 'splayed corridor faces still count as a double wall'
Assert (![StupidTemplate.Patches.ContactStroke]::IsDoubleWallCorridor($leftNormal,$rightNormal,6.5,1)) 'an open room across 6.5 m is not a double wall'
Assert (![StupidTemplate.Patches.ContactStroke]::IsDoubleWallCorridor($up,([UnityEngine.Vector3]::new(0,-1,0)),1.6,1)) 'floor and ceiling never become a corridor'
$nearPalm = [UnityEngine.Vector3]::new(0,-1.6,0.3)
$nearTime = [StupidTemplate.Patches.ContactStroke]::FirstCatchTime($origin,([UnityEngine.Vector3]::new(0,-3,0)),$gravity,$nearPalm,$up,0.9,0.03)
$farTime = [StupidTemplate.Patches.ContactStroke]::FirstCatchTime($origin,([UnityEngine.Vector3]::new(0,-3,0)),$gravity,([UnityEngine.Vector3]::new(0,-3.5,9)),$up,0.9,0.03)
Assert ($nearTime -ge 0.2 -and $nearTime -le 0.55) 'a catch the flight actually reaches reports an imminent arrival time'
Assert ($farTime -lt 0) 'a high far limb the flight never reaches reports no catch time'
Assert ([StupidTemplate.Patches.ContactStroke]::ShouldStageCatchHand($nearTime,0.5,1)) 'receiving palm stages when the catch is imminent and the hand can arrive'
Assert (![StupidTemplate.Patches.ContactStroke]::ShouldStageCatchHand($nearTime,2.5,1)) 'a palm too far away to arrive in time is never extended'
Assert (![StupidTemplate.Patches.ContactStroke]::ShouldStageCatchHand(0.45,0.1,1)) 'a distant catch does not extend the arm early'
Assert (![StupidTemplate.Patches.ContactStroke]::ShouldStageCatchHand(-1,0.1,1)) 'an unreachable flight never stages a catch hand'
Assert (![StupidTemplate.Patches.ContactStroke]::ShouldSwitchWallHand(0.02,$true)) 'handoff requires a brief confirmed acquisition interval'
Assert ([StupidTemplate.Patches.ContactStroke]::ShouldSwitchWallHand(0.07,$true)) 'handoff accepts confirmed destination contact after release'
Assert (![StupidTemplate.Patches.ContactStroke]::ShouldSwitchWallHand(0.07,$false)) 'missing next contact gets a bounded acquisition interval'
Assert (![StupidTemplate.Patches.ContactStroke]::ShouldSwitchWallHand(0.17,$false)) 'timeout alone cannot authorize a nonexistent support handoff'
Assert (![StupidTemplate.Patches.ContactStroke]::ShouldSwitchWallHand(2,$false)) 'long timeout still cannot fabricate contact; production performs bounded retry'
$gazeUp = [UnityEngine.Vector3]::new(0,0.7,0.7).normalized
$gazeDown = [UnityEngine.Vector3]::new(0,-0.7,0.7).normalized
Assert (![StupidTemplate.Patches.ContactStroke]::IsBranchTargetCandidate($origin,([UnityEngine.Vector3]::new(0,-1,2)),$origin,$gazeUp,1)) 'upward intent rejects below branches even when their gaze dot is positive'
Assert (![StupidTemplate.Patches.ContactStroke]::IsBranchTargetCandidate($origin,([UnityEngine.Vector3]::new(0,1,2)),$origin,$gazeDown,1)) 'downward intent rejects above branches even when their gaze dot is positive'
Assert ([StupidTemplate.Patches.ContactStroke]::IsBranchTargetCandidate($origin,([UnityEngine.Vector3]::new(0,1,2)),$origin,$gazeUp,1)) 'upward intent retains feasible above candidates'
Assert ([StupidTemplate.Patches.ContactStroke]::IsBranchTargetCandidate($origin,([UnityEngine.Vector3]::new(0,-1,2)),$origin,$gazeDown,1)) 'downward intent retains feasible below candidates'
Assert (![StupidTemplate.Patches.ContactStroke]::ShouldUseGroundStroke($true,$true,$false)) 'ground below a branch does not enable branch running'
Assert (![StupidTemplate.Patches.ContactStroke]::ShouldUseGroundStroke($true,$false,$true)) 'wall contact takes precedence over ground strokes'
Assert ([StupidTemplate.Patches.ContactStroke]::ShouldUseGroundStroke($true,$false,$false)) 'ordinary ground keeps ground locomotion'
Assert ([Math]::Abs([StupidTemplate.Patches.ContactStroke]::PalmStandoff(0.03)-0.027) -lt 0.00001) 'palm center accounts for native sphere radius'
# Adversarial controller targets: catching/reset/reach correction may NEVER sneak
# a backward or wall-ejecting command past the shared final placement guard.
foreach ($scale in @(0.5,1,2)) {
    $palm = [UnityEngine.Vector3]::new(0,2,0) * $scale
    $normal = [UnityEngine.Vector3]::new(0,0,-1)
    $intent = [UnityEngine.Vector3]::new(0,1,1).normalized
    Assert (![StupidTemplate.Patches.ContactStroke]::IsSafeContactTarget($palm,($palm-$normal*0.02*$scale),$normal,$up,$true)) 'even tiny wall-ejecting pressure is refused'
    Assert (![StupidTemplate.Patches.ContactStroke]::IsSafeContactTarget($palm,($palm+$up*0.1*$scale),$normal,$up,$true)) 'upward planted reset cannot command downward body travel'
    Assert ([StupidTemplate.Patches.ContactStroke]::IsSafeContactTarget($palm,($palm-$up*0.1*$scale),$normal,$up,$true)) 'pure climbing counter-stroke remains authorized'
    Assert (![StupidTemplate.Patches.ContactStroke]::IsSafeContactTarget($palm,($palm+[UnityEngine.Vector3]::new(0,-2,0.2)*$scale),$up,$intent,$false)) 'positive ascent cannot disguise a backwards branch push'
    Assert ([StupidTemplate.Patches.ContactStroke]::IsSafeContactTarget($palm,($palm-$intent*0.1*$scale),$up,$intent,$false)) 'intentional directed branch launch remains authorized'
    Assert (![StupidTemplate.Patches.ContactStroke]::IsSafeContactTarget($palm,($palm-$normal*0.02*$scale),$normal,$origin,$false)) 'holding a tree cannot command outward body motion'
    Assert (![StupidTemplate.Patches.ContactStroke]::IsSafeContactTarget($palm,($palm-$up*0.02*$scale),$normal,$origin,$false)) 'idle hold cannot secretly launch in any direction'
    Assert ([StupidTemplate.Patches.ContactStroke]::IsSafeContactTarget($palm,$palm,$normal,$origin,$false)) 'native resolved hold remains safe'
    foreach ($offset in @(-0.01,0,0.03,0.08)) {
        $resolved = $palm + $normal*$offset*$scale
        $surface = $palm-$up*(6.44*$scale/90)
        $target = [StupidTemplate.Patches.ContactStroke]::WallPushTarget($resolved,$surface,$normal,0.03*$scale,$scale)
        $tolerance = [StupidTemplate.Patches.ContactStroke]::ContactCompression(0.03*$scale,$scale)
        Assert ([Math]::Abs([UnityEngine.Vector3]::Dot(($resolved-$target),$normal)-$tolerance) -lt 0.00001) 'penetrating/over-radius native palms add only bounded cast-entry tolerance'
        Assert ([StupidTemplate.Patches.ContactStroke]::IsSafeContactTarget($resolved,$target,$normal,$up,$true,$tolerance)) 'mesh-verified cast-entry stroke passes final safety guard'
    }
    $catchBranch = [UnityEngine.Vector3]::new(0,1,2)*$scale
    $approach = [StupidTemplate.Patches.ContactStroke]::CatchApproach($origin,$catchBranch,0.95*$scale)
    Assert ([Math]::Abs(($approach-$catchBranch).magnitude-0.6175*$scale) -lt 0.00001) 'planned head arrival leaves the wood within hand reach'
}
Assert ([StupidTemplate.Patches.ContactStroke]::ShouldRetargetBranch($origin,$locked,[UnityEngine.Vector3]::new(0,0,-1))) 'turning away cancels a stale committed target immediately'
Assert (![StupidTemplate.Patches.ContactStroke]::ShouldRetargetBranch($origin,$locked,[UnityEngine.Vector3]::new(0,0.5,1).normalized)) 'small compatible gaze changes do not jitter the catch'
Assert (![StupidTemplate.Patches.ContactStroke]::MatchesBranchIntent([UnityEngine.Vector3]::new(0,2,-1),$gazeUp)) 'vertical fallback cannot pick an above branch behind the heading'
Assert ([StupidTemplate.Patches.ContactStroke]::IsBranchTargetCandidate($origin,[UnityEngine.Vector3]::new(0,0.7,0.5),$origin,$gazeUp,1)) 'nearby upward branch is not excluded by a 1.32m blanket dead zone'
Assert ([StupidTemplate.Patches.ContactStroke]::IsBranchTargetCandidate($origin,[UnityEngine.Vector3]::new(0,-0.7,0.5),$origin,$gazeDown,1)) 'nearby downward branch is selectable for direct handoff'
# Model a moving parent BETWEEN the frame prefix and native FirstIteration.
# Replaying the exact world palm is what prevents child-transform drift reversing a stroke.
foreach ($hz in @(72,90,120)) {
    foreach ($scale in @(0.5,1,2)) {
        foreach ($speed in @(2,8.5,14)) {
            $resolved = [UnityEngine.Vector3]::new(0,-0.45,0)*$scale
            $head = [UnityEngine.Vector3]::new(0,0,0)
            $forward = [UnityEngine.Vector3]::new(0,0,1)
            $target = [StupidTemplate.Patches.ContactStroke]::GroundPushTarget($resolved,$forward,$up,$speed,$scale,(1.0/$hz))
            $bodyStep = $resolved-$target
            Assert ([Math]::Abs($bodyStep.z*$hz/$scale-$speed) -lt 0.0001) 'ground contact intent matches slider rate without head-following cancellation'
            Assert ([StupidTemplate.Patches.ContactStroke]::IsSafeContactTarget($resolved,$target,$up,$forward,$false)) 'actual ground counter-motion passes controller guard'
            foreach ($parentDrift in @([UnityEngine.Vector3]::new(0,-0.02,0),[UnityEngine.Vector3]::new(0,0,0.2),[UnityEngine.Vector3]::new(0.1,0,0))) {
                $movedHead = $head + $parentDrift*$scale
                $consumed = [StupidTemplate.Patches.ContactStroke]::ClampReach($target,$movedHead,0.95*$scale)
                Assert (($consumed-$target).magnitude -lt 0.00001) 'consumed palm remains in commanded world pose despite parent motion'
                Assert (($resolved-$consumed).z -gt 0) 'native sticky counter-motion remains forwards at consumption'
                $release = [StupidTemplate.Patches.ContactStroke]::SafeRelease($resolved,$up,$movedHead,0.95*$scale,0.16*$scale)
                Assert (($release-$movedHead).magnitude -le 0.95001*$scale) 'release target stays inside native reach'
                Assert ([Math]::Abs($release.z-$resolved.z) -lt 0.00001) 'ground release does not reset forward while touching'
            }
        }
        foreach ($normal in @([UnityEngine.Vector3]::new(0,0,-1),[UnityEngine.Vector3]::new(-1,0,0),[UnityEngine.Vector3]::new(1,0,0))) {
            foreach ($intent in @($up,[UnityEngine.Vector3]::new(0,-1,0),[UnityEngine.Vector3]::new(0,1,1).normalized)) {
                $resolved = [UnityEngine.Vector3]::new(0,0,0)
                $candidate = [StupidTemplate.Patches.ContactStroke]::WallPushIntoCandidate($resolved,$normal,$intent,7,$scale,(1.0/$hz),0)
                $target = [StupidTemplate.Patches.ContactStroke]::WallPushTarget($resolved,$candidate,$normal,0.03*$scale,$scale)
                $travel = $intent - $normal*[UnityEngine.Vector3]::Dot($intent,$normal)
                Assert ([UnityEngine.Vector3]::Dot(($resolved-$target),$travel) -gt 0) 'wall/double-wall sticky body movement has the requested vertical/traversal sign'
                Assert ([StupidTemplate.Patches.ContactStroke]::IsSafeContactTarget($resolved,$target,$normal,$intent,$true,([StupidTemplate.Patches.ContactStroke]::ContactCompression(0.03*$scale,$scale)))) 'paired wall stroke is not turned into a hold by the final guard'
            }
        }
    }
}
Assert ([StupidTemplate.Patches.ContactStroke]::CanCatchOnDrop($origin,[UnityEngine.Vector3]::new(0.3,-1,0.3),$origin,$gravity,0.95)) 'lower branch inside the real falling hand envelope is catchable'
Assert (![StupidTemplate.Patches.ContactStroke]::CanCatchOnDrop($origin,[UnityEngine.Vector3]::new(0,-1,3),$origin,$gravity,0.95)) 'downward intent cannot invent horizontal motion to a remote limb'
Assert ([StupidTemplate.Patches.ContactStroke]::CanCatchOnDrop($origin,[UnityEngine.Vector3]::new(0,-1,2),[UnityEngine.Vector3]::new(0,0,4),$gravity,0.95)) 'existing horizontal momentum can make a lower transfer catchable'
Assert ([StupidTemplate.Patches.ContactStroke]::ShouldDropToBranch($origin,[UnityEngine.Vector3]::new(0,-1,2),$gazeDown,1)) 'down gaze authorizes a lower controlled drop/catch'
Assert (![StupidTemplate.Patches.ContactStroke]::ShouldDropToBranch($origin,[UnityEngine.Vector3]::new(0,-1,2),$gazeUp,1)) 'up gaze never selects the drop state'
Assert (![StupidTemplate.Patches.ContactStroke]::ShouldDropToBranch($origin,[UnityEngine.Vector3]::new(0,-1,-2),$gazeDown,1)) 'drop state cannot send the rig behind gaze'
Assert (![StupidTemplate.Patches.ContactStroke]::ShouldReleaseBranch($false,0.2,0.16,0,0,0.2,1)) 'light contact with no rig gain cannot count as a completed launch'
Assert (![StupidTemplate.Patches.ContactStroke]::ShouldReleaseBranch($false,0.2,0.16,2,0,0.2,1)) 'a timed directed push cannot release before the actual catch corridor is reachable'
Assert (![StupidTemplate.Patches.ContactStroke]::ShouldReleaseBranch($true,0.03,0.16,2,0,0.03,1)) 'branch push will not barely tap and release on frame 1 before swinging'
Assert ([StupidTemplate.Patches.ContactStroke]::ShouldReleaseBranch($true,0.08,0.16,2,0,0.08,1)) 'reachable destination can finish push after completing human arm swing'
Assert ([StupidTemplate.Patches.ContactStroke]::ShouldReleaseBranch($false,0,0.16,0,0.13,0.2,1)) 'lost native contact cannot continue an air push'
Assert (![StupidTemplate.Patches.ContactStroke]::ShouldReleaseBranch($false,0.5,0.16,0,0,0.56,1)) 'a stalled branch must retain support instead of a timeout-authorized fall'
# Tight gaze, reach-edge direction and underside acquisition fixtures.
$forward = [UnityEngine.Vector3]::new(0,0,1)
Assert (![StupidTemplate.Patches.ContactStroke]::IsGazeAligned([UnityEngine.Vector3]::new(1,1,0.2),$gazeUp)) 'positive forward dot cannot disguise a mostly sideways branch launch'
Assert (![StupidTemplate.Patches.ContactStroke]::IsSafeContactTarget($origin,[UnityEngine.Vector3]::new(-0.1,-0.1,-0.02),$up,$gazeUp,$false)) 'final placement refuses sideways branch counter-motion'
Assert ([StupidTemplate.Patches.ContactStroke]::IsGazeAligned([UnityEngine.Vector3]::new(0,3,2),$gazeUp)) 'directed upward/forward launch remains allowed'
Assert ([StupidTemplate.Patches.ContactStroke]::ShouldRetargetBranch($origin,[UnityEngine.Vector3]::new(2,1,2),$forward)) '45 degree catch drift retargets instead of retaining the old branch'
Assert ([StupidTemplate.Patches.ContactStroke]::ShouldWrapBranch([UnityEngine.Vector3]::new(0,-1,0),$gazeUp)) 'up gaze from underside starts a top reach'
Assert (![StupidTemplate.Patches.ContactStroke]::ShouldWrapBranch($up,$gazeUp)) 'already top contact never starts an underside reset'
Assert (![StupidTemplate.Patches.ContactStroke]::ShouldWrapBranch([UnityEngine.Vector3]::new(0,-1,0),$gazeDown)) 'down gaze does not climb around overhead wood'
Assert ([StupidTemplate.Patches.ContactStroke]::IsTopBranchContact([UnityEngine.Vector3]::new(0,1,0),$up,[UnityEngine.Vector3]::new(0,1,0),1)) 'real nearby upward facing contact confirms a top handoff'
Assert (![StupidTemplate.Patches.ContactStroke]::IsTopBranchContact([UnityEngine.Vector3]::new(0,1,0),[UnityEngine.Vector3]::new(0,-1,0),[UnityEngine.Vector3]::new(0,1,0),1)) 'underside collider match alone cannot confirm top contact'
foreach ($scale in @(0.5,1,2)) {
    $head = [UnityEngine.Vector3]::new(0,0,0)
    foreach ($palm in @([UnityEngine.Vector3]::new(0,-0.9,0.2),[UnityEngine.Vector3]::new(0,-0.2,0.9))) {
        $palm = $palm*$scale
        $wanted = $palm-[UnityEngine.Vector3]::new(0,0.15,0.15)*$scale
        $limited = [StupidTemplate.Patches.ContactStroke]::ReachLimitedStroke($palm,$wanted,$head,0.95*$scale)
        Assert (($limited-$head).magnitude -le 0.95001*$scale) 'shortened contact stroke respects native reach'
        $step = $palm-$limited
        $original = $palm-$wanted
        Assert ([UnityEngine.Vector3]::Cross($step,$original).magnitude -lt 0.00001) 'reach edge shortens stroke on its original line without sideways correction'
        Assert ([UnityEngine.Vector3]::Dot($step,$original) -ge 0) 'reach edge cannot reverse contact command'
    }
}
# Native sphere shrink, reach exhaustion, precise arrival and vertical-stroke fixtures.
Assert ((Calls $type 'TryPlanBranchCatch') -match 'TryResolveBranchSurface' -and (Calls $type 'TryPlanBranchCatch') -match 'IsFlightCorridorClear') 'launch planning samples real bark and sweeps the actual ballistic arc'
Assert ((Calls $type 'IsFlightCorridorClear') -match 'SphereCast' -and (Calls $type 'IsFlightCorridorClear') -match 'CheckSphere') 'all terrain/wood obstructions and overlapping endpoints participate in corridor checks'
Assert ((Calls $type 'TryCatchCommittedBranch') -match 'IsPalmPathClear' -and (Calls $type 'TryCatchCommittedBranch') -match 'SphereCast') 'free catching palm stages through clear space before a collider-confirmed plant'
Assert ((Calls $type 'RunWallContactStroke') -match 'ShouldRecoverWall') 'wall reach exhaustion/stalls force a confirmed-support recovery'
Assert ((Calls $type 'RunWallContactStroke') -match 'ShouldRecoverClimb') 'scaling keeps a planted stroke while the palm still has travel instead of releasing on a timer'
Assert ((Calls $type 'ExecuteBranchStroke') -match 'IsCatchTimingWindow' -and (Calls $type 'ExecuteBranchStroke') -match 'IsFlightCorridorClear') 'actual release checks sampled surface-side arrival and obstruction, not node distance alone'
Assert ((Calls $type 'SetHandPlacement') -match 'ReachLimitedStroke') 'first placement preserves contact direction before final safety instead of radial reach correction'
Assert ((Calls $type 'ExecuteBranchStroke') -match 'PrepareBranchCatchHand' -and (Calls $type 'PrepareBranchCatchHand') -match 'IsPalmPathClear') 'free hand prepositions in collision-clear space during the push without adding a second anchor'
Assert ((Calls $type 'SetHandPlacement') -match 'HoldContactTarget' -and (Calls $type 'ApplySolverHandCommand') -match 'ContactCompression') 'idle support cast tolerance is wired through initial and consumption-time placement'
Assert ((Calls $type 'ContinueGroundTransitionCore') -match 'GetLastPosition') 'ground-to-surface handoff holds actual resolved support instead of re-compressing a fixed mesh point'
foreach ($scale in @(0.5,1,2)) {
    foreach ($radius in @(0.01,0.03,0.08)) {
        $r = [single]($radius*$scale)
        $compression = [StupidTemplate.Patches.ContactStroke]::ContactCompression($r,$scale)
        Assert ($compression -gt $r*0.005) 'entry depth crosses native 0.995 collision-sphere shrink gap'
        Assert ($compression -le 0.002001*$scale) 'cast tolerance remains capped independently of speed'
    }
    $palm = [UnityEngine.Vector3]::new(0,0,0)
    $arrive = [UnityEngine.Vector3]::new(0,0.5,0.3)*$scale
    Assert ([StupidTemplate.Patches.ContactStroke]::IsCatchWindow($arrive,$palm,$up,0.95*$scale,0.03*$scale)) 'above-top arrival inside precise palm envelope is catchable'
    Assert (![StupidTemplate.Patches.ContactStroke]::IsCatchWindow([UnityEngine.Vector3]::new(0,-0.4,0)*$scale,$palm,$up,0.95*$scale,0.03*$scale)) 'head below top is not a through-wood top catch'
    Assert (![StupidTemplate.Patches.ContactStroke]::IsCatchWindow([UnityEngine.Vector3]::new(0,0.5,1)*$scale,$palm,$up,0.95*$scale,0.03*$scale)) 'narrow catch envelope rejects distant arrival'
    Assert ([StupidTemplate.Patches.ContactStroke]::IsTransferVelocityReady([UnityEngine.Vector3]::new(0,4,2)*$scale,[UnityEngine.Vector3]::new(0,4,2)*$scale,$scale)) 'measured requested velocity accepts vertical hit-off'
    Assert (![StupidTemplate.Patches.ContactStroke]::IsTransferVelocityReady([UnityEngine.Vector3]::new(3,0,2)*$scale,[UnityEngine.Vector3]::new(0,4,2)*$scale,$scale)) 'sideways or short velocity cannot finish an upward hit'
    foreach ($normal in @($up,[UnityEngine.Vector3]::new(0,-1,0),[UnityEngine.Vector3]::new(0,0,-1),[UnityEngine.Vector3]::new(1,0.2,0).normalized)) {
        $held = [StupidTemplate.Patches.ContactStroke]::HoldContactTarget($palm,$normal,0.03*$scale,$scale)
        $tolerance = [StupidTemplate.Patches.ContactStroke]::ContactCompression(0.03*$scale,$scale)
        Assert ([StupidTemplate.Patches.ContactStroke]::IsSafeContactTarget($palm,$held,$normal,$origin,$false,$tolerance)) 'top/under/side support cast-entry hold passes production guard'
        Assert ([UnityEngine.Vector3]::Cross(($palm-$held),$normal).magnitude -lt 0.00001) 'support hold has no tangential travel or sideways drag'
        Assert (![StupidTemplate.Patches.ContactStroke]::IsSafeContactTarget($palm,($held-$normal*0.01*$scale),$normal,$origin,$false,$tolerance)) 'support hold cannot silently gain deep compression'
        Assert (![StupidTemplate.Patches.ContactStroke]::IsSafeContactTarget($palm,($held+[UnityEngine.Vector3]::Cross($normal,[UnityEngine.Vector3]::new(0.7,0.2,0.1))*0.01*$scale),$normal,$origin,$false,$tolerance)) 'idle support refuses non-normal commands'
    }
    foreach ($hz in @(72,90,120)) {
        $launch = [UnityEngine.Vector3]::new(0,4,2)*$scale
        $resolved = [UnityEngine.Vector3]::new(0,-0.2,0.3)*$scale
        $surface = $resolved-$forward*(2*$scale/$hz)
        $target = [StupidTemplate.Patches.ContactStroke]::BranchPushTarget($resolved,$surface,$up,$launch,(1.0/$hz))
        Assert ($target.y -lt $resolved.y) 'upward route produces a real downward hand command, not an idle pose'
        Assert ([StupidTemplate.Patches.ContactStroke]::IsSafeContactTarget($resolved,$target,$up,$launch,$false)) 'vertical hit-down command survives final placement guard'
    }
}
Assert ([StupidTemplate.Patches.ContactStroke]::ShouldRecoverWall($true,$false,0,0.5,0,0.04)) 'native contact at exhausted reach starts recovery even when the stroke is zero'
Assert ([StupidTemplate.Patches.ContactStroke]::ShouldRecoverWall($true,$true,0,0.5,0.19,0.2)) 'no wall gain triggers recovery rather than indefinite buzzing'
Assert (![StupidTemplate.Patches.ContactStroke]::ShouldRecoverWall($false,$false,0,0.5,0.2,0.5)) 'unconfirmed acquisition does not invent a support recovery'
Assert (![StupidTemplate.Patches.ContactStroke]::ShouldRecoverWall($true,$true,0.1,0.5,0,0.1)) 'useful unfinished wall travel keeps pushing'
Assert ([StupidTemplate.Patches.ContactStroke]::ShouldRecoverWall($true,$true,0.5,0.5,0,0.1)) 'achieved wall travel begins next support acquisition'
Assert (![StupidTemplate.Patches.ContactStroke]::ShouldRecoverClimb($true,$true,$false,0.12)) 'climbing keeps pushing on a real stroke regardless of how long it has been held'
Assert ([StupidTemplate.Patches.ContactStroke]::ShouldRecoverClimb($true,$true,$false,0.20)) 'a climbing stroke that stops making contact progress still hands off'
Assert (![StupidTemplate.Patches.ContactStroke]::ShouldRecoverClimb($true,$true,$false,0.05)) 'fresh climbing stroke is never interrupted'
Assert ([StupidTemplate.Patches.ContactStroke]::ShouldRecoverClimb($true,$true,$true,0)) 'climbing hands off once the arm runs out of travel'
Assert ([StupidTemplate.Patches.ContactStroke]::ShouldRecoverClimb($true,$false,$false,0)) 'lost climbing contact recovers to the staged palm'
Assert (![StupidTemplate.Patches.ContactStroke]::ShouldRecoverClimb($false,$false,$false,0.5)) 'unconfirmed climbing acquisition does not invent a recovery'
foreach ($time in @(0.18,0.42,0.78,1.38)) {
    $launch = [UnityEngine.Vector3]::new(0,0,0)
    $destination = [UnityEngine.Vector3]::new(0,1,2)
    $ok = [StupidTemplate.Patches.ContactStroke]::TryTransferAtTime($origin,$destination,$gravity,$time,20,$up,[ref]$launch)
    Assert $ok 'representative alternate transfer angle respects top normal/speed cap'
    Assert (([StupidTemplate.Patches.ContactStroke]::PredictPosition($origin,$launch,$gravity,$time)-$destination).magnitude -lt 0.00001) 'each alternate angle hits the exact planned head arrival'
}
$launch = [UnityEngine.Vector3]::new(0,0,0)
Assert (![StupidTemplate.Patches.ContactStroke]::TryTransferAtTime($origin,[UnityEngine.Vector3]::new(0,1,2),$gravity,0,20,$up,[ref]$launch)) 'zero flight time cannot produce invalid launch intent'
Assert (![StupidTemplate.Patches.ContactStroke]::TryTransferAtTime($origin,[UnityEngine.Vector3]::new(0,1,2),$gravity,0.42,7,[UnityEngine.Vector3]::new(0,-1,0),[ref]$launch)) 'upward transfer cannot push through an underside'
# Activation is a native-contact acquisition, not a first-frame launch.
Assert ((Calls $type 'BeginHandCommandFrame') -match 'ResetContactStrokes') 'activation edge resets stale launch and departure state'
Assert ((Calls $type 'AutoBranch') -match 'TryAcquireStandingBranch') 'standing on a branch has a support-first acquisition path'
Assert ((Calls $type 'TryAcquireStandingBranch') -match 'TryPlaceBranchAcquisition' -and (Calls $type 'TryAcquireStandingBranch') -notmatch 'BeginBranchStroke') 'under-head mesh probe cannot fabricate a native hit-off'
Assert ((Calls $type 'BeginBranchStroke') -match 'SettleBranchSupport') 'infeasible direct-hit fallback still waits for settled support before route planning'
Assert ((Calls $type 'TryPlaceBranchAcquisition') -match 'SphereCast' -and (Calls $type 'TryPlaceBranchAcquisition') -match 'AcquisitionTarget') 'first-contact step is stopped at actual sphere hit with bounded compression'
Assert ((Calls $type 'ObserveContactResult') -match 'get_linearVelocity') 'flight feedback reads native outgoing rigidbody velocity, not prefix-only head travel'
Assert ((Calls $type 'ExecuteBranchStroke') -match 'NativeBranchLaunchGain' -and (Calls $type 'ExecuteBranchStroke') -match 'BranchStrokeVelocity') 'real hand strokes account for native gain and ramp rather than instant full launch'
Assert ((Calls $type 'GetGazeTargetedBranch') -match 'Physics::Raycast' -and (Calls $type 'GetGazeTargetedBranch') -match 'IsBranchSurface') 'actual gaze-hit bark takes priority over approximate offsets'
Assert ((Calls $type 'BeginBranchStroke') -notmatch 'StartBranchTopPull|TryBeginDirectionalBranchStroke' -and (Calls $type 'BeginBranchStroke') -match 'TryPlanBranchCatch') 'blocked direct-hit fallback retains verified catch planning rather than manufacturing a sideways leap'
Assert ((Calls $type 'ApplySolverHandCommand') -match 'HoldContactTarget') 'unsafe consumption-time branch command retains reachable support instead of dropping it'
Assert ((Calls $type 'ExecuteBranchStroke') -match 'IsDirectedDeparture') 'timed release rejects a sideways or backward outgoing trajectory'
$releaseOperands = (($type.Methods | Where-Object Name -eq 'ExecuteBranchStroke').Body.Instructions | Where-Object Operand | ForEach-Object { $_.Operand.ToString() }) -join "`n"
Assert ($releaseOperands -match '::observedDepartureVelocity' -and $releaseOperands -match '::wasColliding') 'release uses measured departure sample and waits for collision-clear feedback'
$physicalOperands = (($type.Methods | Where-Object Name -eq 'CheckPhysicalBranchContact').Body.Instructions | Where-Object Operand | ForEach-Object { $_.Operand.ToString() }) -join "`n"
Assert ($physicalOperands -notmatch '::failedWoodUntil|::lastSwungTimestamp' -and $physicalOperands -match '::releasedWoodUntil') 'failed acquisition cannot blacklist native support; intentional release alone excludes its local source briefly'
$settlingInstructions = @((($type.Methods | Where-Object Name -eq 'BeginBranchStroke').Body.Instructions) | Where-Object { $_.OpCode.Name -match '^call' })
$settleIndex = -1; $planIndex = -1
for ($i=0; $i -lt $settlingInstructions.Count; $i++) {
    if ($settlingInstructions[$i].Operand.ToString() -match '::SettleBranchSupport') { $settleIndex=$i }
    if ($planIndex -lt 0 -and $settlingInstructions[$i].Operand.ToString() -match '::TryPlanBranchCatch') { $planIndex=$i }
}
Assert ($settleIndex -ge 0 -and $planIndex -gt $settleIndex) 'settling gate precedes fallback route planning, not the direct hit'
foreach ($hz in @(72,90,120)) {
    [single]$dt = 1.0/$hz
    Assert (![StupidTemplate.Patches.ContactStroke]::IsSupportSettled($true,$false,1)) 'fresh contact never bypasses native previous-contact confirmation'
    Assert (![StupidTemplate.Patches.ContactStroke]::IsSupportSettled($false,$true,1)) 'lost support cannot count as settled'
    Assert (![StupidTemplate.Patches.ContactStroke]::IsSupportSettled($true,$true,$dt)) 'first activation frame cannot command a full hit-off'
    Assert ([StupidTemplate.Patches.ContactStroke]::IsSupportSettled($true,$true,0.05)) 'settled support can progress without a long animation delay'
    foreach ($scale in @(0.5,1,2)) {
        $start = [UnityEngine.Vector3]::new(0,0,0)
        $goal = [UnityEngine.Vector3]::new(0,-1,0)*$scale
        [single]$compression = [StupidTemplate.Patches.ContactStroke]::ContactCompression(0.03*$scale,$scale)
        $plant = [StupidTemplate.Patches.ContactStroke]::AcquisitionTarget($start,$goal,6*$scale,$dt,0.01*$scale,$compression)
        Assert ($plant.magnitude -le (0.01*$scale+$compression+0.000001)) 'activation cannot overshoot the sphere hit by an entire palm radius'
        Assert ($plant.y -lt 0 -and [Math]::Abs($plant.x)+[Math]::Abs($plant.z) -lt 0.00001) 'acquisition follows the actual surface approach without side kick'
        $free = [StupidTemplate.Patches.ContactStroke]::AcquisitionTarget($start,$goal,6*$scale,$dt,-1,$compression)
        Assert ([Math]::Abs($free.magnitude-6*$scale*$dt) -lt 0.00001) 'free acquisition uses bounded frame-rate-scaled hand speed'
        $desired = [UnityEngine.Vector3]::new(0,4,3)*$scale
        $previous = $start
        for ($i=1; $i -le [Math]::Ceiling(0.2*$hz); $i++) {
            $stroke = [StupidTemplate.Patches.ContactStroke]::BranchStrokeVelocity($desired,$previous,1.25,($i*$dt),$scale,$dt)
            Assert (($stroke-$previous).magnitude -le 65*$scale*$dt+0.00001) 'stroke acceleration is bounded at headset refresh rate'
            Assert ([UnityEngine.Vector3]::Cross($stroke,$desired).magnitude -lt 0.00001) 'ramped activation stroke preserves target direction'
            Assert ($stroke.magnitude -le $desired.magnitude*1.04+0.00001) 'hand motion drives a full strong human arm swing'
            $previous = $stroke
        }
        Assert (($previous-$desired*1.04).magnitude -lt 0.001) 'ramped stroke converges to full human swing target'
    }
}
$zero = [UnityEngine.Vector3]::new(0,0,0)
$motion = [UnityEngine.Vector3]::new(0,3,4)
$target = [StupidTemplate.Patches.ContactStroke]::PredictPosition($zero,$motion,$gravity,0.5)-$up*0.3
Assert ([StupidTemplate.Patches.ContactStroke]::IsCatchTimingWindow($zero,$motion,$gravity,$target,$up,0.95,0.03,0.5,0.06)) 'representative directed arc leaves a multi-frame catch window'
Assert (![StupidTemplate.Patches.ContactStroke]::IsCatchTimingWindow($zero,$motion,$gravity,$target,$up,0.95,0.03,0.15,0.06)) 'early trajectory is not mistaken for destination arrival'
Assert (![StupidTemplate.Patches.ContactStroke]::IsCatchTimingWindow($zero,$motion,$gravity,$target,$up,0.95,0.03,0.95,0.06)) 'late passed destination does not license release'
$fast = [UnityEngine.Vector3]::new(0,0,30)
$blinkTarget = [UnityEngine.Vector3]::new(0,-0.2,6)
Assert ([StupidTemplate.Patches.ContactStroke]::IsCatchWindow([UnityEngine.Vector3]::new(0,0,6),$blinkTarget,$up,0.95,0.03)) 'single sample of fast pass can appear reachable'
Assert (![StupidTemplate.Patches.ContactStroke]::IsCatchTimingWindow($zero,$fast,$zero,$blinkTarget,$up,0.95,0.03,0.2,0.06)) 'one-frame fast pass is not a usable receiving-hand catch window'
Assert ([StupidTemplate.Patches.ContactStroke]::IsDirectedDeparture($motion,[UnityEngine.Vector3]::new(0,1,3),$forward,1)) 'on-target outgoing velocity retains planned launch'
Assert (![StupidTemplate.Patches.ContactStroke]::IsDirectedDeparture([UnityEngine.Vector3]::new(3,3,4),[UnityEngine.Vector3]::new(0,1,3),$forward,1)) 'side drift previously inside gaze cone is rejected by precise departure check'
Assert (![StupidTemplate.Patches.ContactStroke]::IsDirectedDeparture([UnityEngine.Vector3]::new(0,3,-4),[UnityEngine.Vector3]::new(0,1,3),$forward,1)) 'backward velocity cannot release toward looked-at branch'
# Automatic support and tree/directional policy: real wood still owns propulsion.
Assert ((Calls $type 'AutoBranch') -match 'TryAutomaticWoodContact') 'active controller can acquire reachable wood without manual touch or staring at the support'
Assert ((Calls $type 'TryAutomaticWoodContact') -match 'Physics::Raycast' -and (Calls $type 'TryAutomaticWoodContact') -match 'IsPalmPathClear' -and (Calls $type 'TryAutomaticWoodContact') -match 'TryPlaceBranchAcquisition') 'all-direction support proposals are actual geometry with clear palm paths and bounded acquisition'
Assert (@($type.Methods | Where-Object Name -eq 'TryBeginDirectionalBranchStroke').Count -eq 0) 'unsafe no-destination branch launch was removed, not left as a reachable fallback'
Assert ((Calls $type 'CheckPhysicalBranchContact') -match 'WantsTreeScaling' -and (Calls $type 'ExecuteWallStroke') -match 'WantsTreeScaling') 'tree contacts select scaling only for deliberately steep-up gaze'
Assert ((Calls $type 'ExecuteWallStroke') -match 'BeginBranchStroke') 'tree wall fallback dispatches ordinary gaze to hit-off rather than automatic climb'
Assert ((Calls $type 'BuildWallStrokePose') -match 'ShouldReplantFacet' -and (Calls $type 'ExecuteBranchStroke') -match 'ShouldReplantFacet') 'wall and wood seam changes replant before an old-plane push crosses facets'
Assert ((Calls $type 'BeginBranchStroke') -match 'TryReplantBranchSupport' -and (Calls $type 'TryReplantBranchSupport') -match 'TryPlaceBranchAcquisition') 'stalled branch push can reposition the other actual palm instead of looping the same exhausted stroke'
$skimOperands = (($type.Methods | Where-Object Name -eq 'RunWallContactStroke').Body.Instructions | Where-Object Operand | ForEach-Object { $_.Operand.ToString() }) -join "`n"
Assert ($skimOperands -match '::isSliding') 'wall rhythm distinguishes native sliding contacts from static support'
Assert (![StupidTemplate.Patches.ContactStroke]::WantsTreeScaling([UnityEngine.Vector3]::new(0,0,1))) 'level tree gaze never selects scaling'
Assert (![StupidTemplate.Patches.ContactStroke]::WantsTreeScaling([UnityEngine.Vector3]::new(0,0.9,0.43589))) 'moderately high tree gaze still selects hit-off'
Assert ([StupidTemplate.Patches.ContactStroke]::WantsTreeScaling([UnityEngine.Vector3]::new(0,0.96,0.28))) 'near-straight-up gaze requests explicit tree scaling'
Assert (![StupidTemplate.Patches.ContactStroke]::WantsTreeScaling([UnityEngine.Vector3]::new(0,-1,0))) 'down gaze is not scaling-up mode'
Assert (![StupidTemplate.Patches.ContactStroke]::ShouldReplantFacet($up,[UnityEngine.Vector3]::new(0,0.999,0.01).normalized)) 'tiny facet noise does not restart useful contact'
Assert ([StupidTemplate.Patches.ContactStroke]::ShouldReplantFacet($up,[UnityEngine.Vector3]::new(0,0.8,0.6))) 'hard polygon seam cancels old-plane stroke'
Assert ([StupidTemplate.Patches.ContactStroke]::ShouldReplantFacet($zero,$up)) 'missing normal cannot authorize a seam push'
foreach ($scale in @(0.5,1,2)) {
    foreach ($normal in @($up,[UnityEngine.Vector3]::new(0,0,-1),[UnityEngine.Vector3]::new(1,0,0),[UnityEngine.Vector3]::new(0,-1,0))) {
        foreach ($gaze in @($up,[UnityEngine.Vector3]::new(0,-1,0),$forward,[UnityEngine.Vector3]::new(1,0,0),[UnityEngine.Vector3]::new(0,0.7,0.7).normalized)) {
            $directed = $zero
            $ok = [StupidTemplate.Patches.ContactStroke]::TryDirectionalLaunch($gaze,$normal,6*$scale,[ref]$directed)
            if ($ok) {
                Assert ([UnityEngine.Vector3]::Dot($directed,$normal) -ge -0.00001) 'directional stroke never tries to propel through supporting wood'
                Assert ([UnityEngine.Vector3]::Dot($directed,$gaze) -gt 0) 'authorized hit has positive gaze travel'
                Assert ([Math]::Abs($directed.magnitude-6*$scale) -lt 0.00001) 'directional hit respects speed/scale bound'
                $heading = [UnityEngine.Vector3]::new($gaze.x,0,$gaze.z)
                $horizontal = [UnityEngine.Vector3]::new($directed.x,0,$directed.z)
                if ($heading.sqrMagnitude -gt 0.04) {
                    Assert ([UnityEngine.Vector3]::Dot($heading.normalized,$horizontal.normalized) -ge 0.97999) 'tree hit cannot convert requested heading into sideways/backward ejection'
                }
                foreach ($hz in @(72,90,120)) {
                    $palm = [UnityEngine.Vector3]::new(0,0,0)
                    $candidate = [StupidTemplate.Patches.ContactStroke]::BranchPushCandidate($palm,$directed,$normal,$scale,(1.0/$hz),0)
                    Assert ([StupidTemplate.Patches.ContactStroke]::IsSafeContactTarget($palm,$candidate,$normal,$directed,$false)) 'authorized target-free wood push passes final command guard'
                }
            }
        }
    }
}
$directed = $zero
Assert ([StupidTemplate.Patches.ContactStroke]::TryDirectionalLaunch($up,$up,6,[ref]$directed)) 'straight-up top hit works with no destination marker'
Assert ($directed.y -gt 5.99 -and [Math]::Abs($directed.x)+[Math]::Abs($directed.z) -lt 0.00001) 'pure up intent stays vertical rather than being reduced to a horizontal vault'
Assert (![StupidTemplate.Patches.ContactStroke]::TryDirectionalLaunch($forward,[UnityEngine.Vector3]::new(0,0,-1),6,[ref]$directed)) 'looking into a trunk does not fabricate an away/backwards hit or secretly climb'
Assert (![StupidTemplate.Patches.ContactStroke]::TryDirectionalLaunch($up,[UnityEngine.Vector3]::new(0,-1,0),6,[ref]$directed)) 'underside still needs a real reach-around before ascending through wood'
Assert (![StupidTemplate.Patches.ContactStroke]::TryDirectionalLaunch([UnityEngine.Vector3]::new(0,-1,0),$up,6,[ref]$directed)) 'down from top is a clear gravity release, not a forced through-branch push'
# Reported failures: downward hit with upward pitch; side contact missing cast entry;
# near-vertical scaling wobble; unreachable branch from ground lacking a launch.
Assert (![StupidTemplate.Patches.ContactStroke]::IsGazeAligned([UnityEngine.Vector3]::new(0,-1,3),[UnityEngine.Vector3]::new(0,0.5,0.8660254))) 'up-gaze rejects a downward hit even when horizontal heading and total dot agree'
Assert (![StupidTemplate.Patches.ContactStroke]::IsGazeAligned([UnityEngine.Vector3]::new(0,1,3),[UnityEngine.Vector3]::new(0,-0.5,0.8660254))) 'down-gaze rejects opposite vertical propulsion'
Assert ((Calls $type 'ExecuteBranchStroke') -match 'BranchContactTarget' -and (Calls $type 'ExecuteBranchStroke') -match 'IsUsefulBranchContact') 'active branch push includes cast entry and refuses a newly opposing underside'
Assert ((Calls $type 'BuildWallStrokePose') -match 'TryPlaceBranchAcquisition') 'wall planting uses bounded sphere-hit acquisition rather than snapping into geometry'
Assert ((Calls $type 'StartGroundTransition') -match 'TryStartGroundBranchLaunch' -and (Calls $type 'ContinueGroundTransitionCore') -match 'ContinueGroundBranchLaunch') 'out-of-reach ground branch enters a persistent single-arm launch controller'
Assert ((Calls $type 'ContinueGroundBranchLaunch') -match 'BranchPushCandidate' -and (Calls $type 'ContinueGroundBranchLaunch') -match 'ReleaseWallHand' -and (Calls $type 'ContinueGroundBranchLaunch') -match 'IsTransferVelocityReady') 'single-arm ground push uses native counter-motion, releases the other anchor and measures departure'
Assert ((Calls $type 'TryReplantBranchSupport') -match 'TryBranchLaunchDirection') 'replant cannot confirm an opposing underside as useful upward support'
foreach ($hz in @(72,90,120)) {
    foreach ($scale in @(0.5,1,2)) {
        $radius = [single](0.03*$scale)
        $tolerance = [StupidTemplate.Patches.ContactStroke]::ContactCompression($radius,$scale)
        foreach ($normal in @($up,[UnityEngine.Vector3]::new(1,0,0),[UnityEngine.Vector3]::new(0,0,-1),[UnityEngine.Vector3]::new(0,0.8,-0.6))) {
            foreach ($gaze in @($up,[UnityEngine.Vector3]::new(1,0.6,0).normalized,[UnityEngine.Vector3]::new(0,0.5,0.8660254))) {
                $launch = $zero
                if (![StupidTemplate.Patches.ContactStroke]::TryDirectionalLaunch($gaze,$normal,5*$scale,[ref]$launch)) { continue }
                $candidate = [StupidTemplate.Patches.ContactStroke]::BranchPushCandidate($zero,$launch,$normal,$scale,(1.0/$hz),0)
                $target = [StupidTemplate.Patches.ContactStroke]::BranchContactTarget($zero,$candidate,$normal,$launch,$radius,$scale)
                $bodyStep = $zero-$target
                $entry = [UnityEngine.Vector3]::Dot(($candidate-$target),$normal)
                Assert ([Math]::Abs($entry-$tolerance) -lt 0.000001) 'every approved branch face crosses the native sphere-shrink contact gap'
                Assert ($bodyStep.y -gt 0) 'upward branch command has positive lift on side/top/sloped bark'
                Assert ([StupidTemplate.Patches.ContactStroke]::IsSafeContactTarget($zero,$target,$normal,$launch,$false,$tolerance)) 'side/top lift survives the actual final command guard'
                if ([UnityEngine.Vector3]::Dot($launch.normalized,$normal) -gt 0.02) {
                    Assert ([UnityEngine.Vector3]::Cross($bodyStep,$launch).magnitude -lt 0.00001) 'cast entry does not deflect directed outward launch sideways'
                } else {
                    Assert ([UnityEngine.Vector3]::Dot($bodyStep,$normal) -le $tolerance+0.000001) 'tangent side hit adds only bounded contact entry, not an away kick'
                }
                $reverse = [UnityEngine.Vector3]::new(0,0.04*$scale,-0.1*$scale)
                Assert (![StupidTemplate.Patches.ContactStroke]::IsSafeContactTarget($zero,$reverse,$normal,$gaze,$false,$tolerance)) 'cast-entry permission never licenses a downward branch stroke'
            }
        }
        foreach ($normal in @([UnityEngine.Vector3]::new(1,0,0),[UnityEngine.Vector3]::new(0,0,-1))) {
            foreach ($gaze in @($up,[UnityEngine.Vector3]::new(0.1,0.99,0.1).normalized)) {
                $travel = [StupidTemplate.Patches.ContactStroke]::ScalingDirection($gaze,$normal)
                Assert ($travel.y -gt 0.99999) 'near-straight-up scaling has no lateral wobble from small headset yaw'
                $candidate = [StupidTemplate.Patches.ContactStroke]::WallPushIntoCandidate($zero,$normal,$travel,7,$scale,(1.0/$hz),0)
                $target = [StupidTemplate.Patches.ContactStroke]::WallPushTarget($zero,$candidate,$normal,$radius,$scale)
                Assert ($target.y -lt 0) 'wall ascent is a downward palm stroke, never an upward planted reset'
                Assert ([UnityEngine.Vector3]::Dot(($zero-$target),$normal) -le $tolerance+0.000001) 'wall stroke has only capped cast-entry pressure'
            }
        }
        # Directly-overhead ground launch is one downward arm; diagonal follows the target.
        foreach ($launch in @(([UnityEngine.Vector3]::new(0,5,0)*$scale),([UnityEngine.Vector3]::new(0,4,3)*$scale))) {
            $candidate = [StupidTemplate.Patches.ContactStroke]::BranchPushCandidate($zero,$launch,$up,$scale,(1.0/$hz),0)
            Assert ($candidate.y -lt 0 -and [UnityEngine.Vector3]::Cross(($zero-$candidate),$launch).magnitude -lt 0.00001) 'ground launch palm moves straight down or down-back according to target placement'
        }
    }
}
# Sweep sloped underside/side normals rather than testing only axis-aligned bark.
foreach ($pitch in @(20,35,55,80,90)) {
    $r = $pitch*[Math]::PI/180
    $gaze = [UnityEngine.Vector3]::new(0,[Math]::Sin($r),[Math]::Cos($r))
    foreach ($tilt in @(-90,-70,-45,-20,0,20,45,70,90)) {
        $r = $tilt*[Math]::PI/180
        foreach ($yaw in @(0,45,90,135,180,225,270,315)) {
            $y = $yaw*[Math]::PI/180
            $normal = [UnityEngine.Vector3]::new([Math]::Cos($r)*[Math]::Sin($y),[Math]::Sin($r),[Math]::Cos($r)*[Math]::Cos($y))
            $launch = $zero
            $ok = [StupidTemplate.Patches.ContactStroke]::TryDirectionalLaunch($gaze,$normal,6,[ref]$launch)
            if ($ok) {
                Assert ($launch.y -ge 0 -and [StupidTemplate.Patches.ContactStroke]::IsGazeAligned($launch,$gaze)) 'all accepted sloped-face up-gaze launches retain nonnegative lift and requested heading'
                Assert ([UnityEngine.Vector3]::Dot($launch,$normal) -ge -0.00001) 'sloped-face directional intent never goes through its support'
            }
        }
    }
}
Assert (![StupidTemplate.Patches.ContactStroke]::IsUsefulBranchContact([UnityEngine.Vector3]::new(0,-1,0),$up)) 'underside is not useful support for an upward hit'
Assert ([StupidTemplate.Patches.ContactStroke]::IsUsefulBranchContact([UnityEngine.Vector3]::new(1,0,0),$up)) 'branch side is usable upward support, not restricted to the branch top'
Assert ([StupidTemplate.Patches.ContactStroke]::IsDirectedDeparture([UnityEngine.Vector3]::new(0,5,0),[UnityEngine.Vector3]::new(0.4,1,0.2),$up,1)) 'pure upward departure can catch an off-center limb within arm reach without invented horizontal velocity'
Assert (![StupidTemplate.Patches.ContactStroke]::IsDirectedDeparture([UnityEngine.Vector3]::new(2,5,0),[UnityEngine.Vector3]::new(0.4,1,0.2),$up,1)) 'straight-up intent still refuses substantial lateral departure drift'
# Exact-gaze transfers search reachable catches, never rotate intent toward a marker.
foreach ($scale in @(0.5,1,2)) {
    foreach ($gaze in @($up,[UnityEngine.Vector3]::new(0,0.6,0.8))) {
        $launch = $zero
        $wanted = $gaze*(5*$scale)
        $palm = [StupidTemplate.Patches.ContactStroke]::PredictPosition($zero,$wanted,$gravity,0.45)-$up*(0.25*$scale)
        Assert ([StupidTemplate.Patches.ContactStroke]::TryGazeTransferAtTime($zero,$palm,$up,0.95*$scale,0.03*$scale,$gravity,0.45,7*$scale,$up,$gaze,[ref]$launch)) 'representative pure-up/diagonal gaze admits a real catch inside reach'
        Assert ([UnityEngine.Vector3]::Cross($launch,$gaze).magnitude -lt 0.00001) 'transfer launch follows exact gaze, not a minimum-speed marker heading'
        Assert ([StupidTemplate.Patches.ContactStroke]::IsCatchWindow(([StupidTemplate.Patches.ContactStroke]::PredictPosition($zero,$launch,$gravity,0.45)),$palm,$up,0.95*$scale,0.03*$scale)) 'exact gaze transfer really enters the compiled catch envelope'
        $far = $palm+[UnityEngine.Vector3]::new(3*$scale,0,0)
        Assert (![StupidTemplate.Patches.ContactStroke]::TryGazeTransferAtTime($zero,$far,$up,0.95*$scale,0.03*$scale,$gravity,0.45,7*$scale,$up,$gaze,[ref]$launch)) 'off-gaze catch cannot redirect a launch sideways just to reach a marker'
    }
}
# Reliability-first changes supersede the previous intentional no-catch launch policy.
foreach ($name in @('redwall','Red Wall (2)','red_wall','red-wall','CrimsonWall','crimson wall material','pit upper slippery wall')) {
    Assert ([StupidTemplate.Patches.ContactStroke]::IsRedWallName($name)) "explicit red-wall identity recognized: $name"
}
foreach ($name in @('pit lower slippery wall','ice wall','glacier','pitregularwallV4 Variant (PostHoverboard)','barrier','rim','canyon','verticalwall','redwood tree','red wall slippery')) {
    Assert (![StupidTemplate.Patches.ContactStroke]::IsRedWallName($name)) "ordinary/slippy/wood surface is not red-wall identity: $name"
}
foreach ($red in @($false,$true)) {
    foreach ($time in @(0,0.02,0.059,0.061,0.4)) {
        Assert ([StupidTemplate.Patches.ContactStroke]::ShouldSlipSlap($red,$time) -eq ($red -and $time -ge 0.06)) 'only explicit red walls enter timed slip-slap'
    }
}
Assert ([StupidTemplate.Patches.ContactStroke]::CanRetainWallSupport($true,$true,$false)) 'ordinary slippery contact is not forcibly discarded as a red-wall slap'
Assert (![StupidTemplate.Patches.ContactStroke]::CanRetainWallSupport($true,$true,$true)) 'actual red-wall sliding contact may release for the next slap'
Assert (![StupidTemplate.Patches.ContactStroke]::CanRetainWallSupport($false,$false,$false)) 'missing wall support cannot be retained by policy alone'
foreach ($scale in @(0.5,1,2)) {
    foreach ($normal in @($up,[UnityEngine.Vector3]::new(1,0,0),[UnityEngine.Vector3]::new(0,0,1))) {
        Assert ([StupidTemplate.Patches.ContactStroke]::IsForwardCatch([UnityEngine.Vector3]::new(0,3,4)*$scale,$normal,$scale)) 'top/side/with-motion catch is allowed without horizontal braking normal'
    }
    Assert (![StupidTemplate.Patches.ContactStroke]::IsForwardCatch([UnityEngine.Vector3]::new(0,3,4)*$scale,[UnityEngine.Vector3]::new(0,0,-1),$scale)) 'front-face catch that stops forward motion is rejected'
    Assert ([StupidTemplate.Patches.ContactStroke]::IsForwardCatch([UnityEngine.Vector3]::new(0,4,0)*$scale,[UnityEngine.Vector3]::new(0,-1,0),$scale)) 'vertical native catching is not mistaken for horizontal backwards knockback'
}
foreach ($hasPlan in @($false,$true)) {
    foreach ($clear in @($false,$true)) {
        foreach ($directed in @($false,$true)) {
            foreach ($window in @($false,$true)) {
                Assert ([StupidTemplate.Patches.ContactStroke]::CanReleaseToCatch($hasPlan,$clear,$directed,$window) -eq ($hasPlan -and $clear -and $directed -and $window)) 'release requires the entire real-plan/path/direction/window conjunction'
            }
        }
    }
}
Assert ((Calls $type 'IsRedWallSurface') -notmatch 'GetSlidePercentage|get_slipperyMaterial' -and (Calls $type 'IsRedWallSurface') -match 'IsRedWallName') 'red-wall classification does not infer identity from native slipperiness'
Assert ((Calls $type 'RunWallContactStroke') -match 'ShouldSlipSlap' -and (Calls $type 'RunWallContactStroke') -match 'IsRedWallSurface' -and (Calls $type 'RunWallContactStroke') -match 'CanRetainWallSupport') 'wall cadence and hand retention both distinguish red wall from slippery material'
Assert ((Calls $type 'BuildWallStrokePose') -match 'TryFindWallPlant' -and (Calls $type 'BuildWallStrokePose') -match 'TryVerifiedStrokeStep') 'wall entry searches local neighboring facets and shortens strokes at bumps'
Assert ((Calls $type 'TryFindWallPlant') -match 'Physics::Raycast' -and (Calls $type 'TryFindWallPlant') -match 'IsPalmPathClear') 'adaptive wall plants require real reachable geometry and a clear palm path'
Assert ((Calls $type 'RunWallContactStroke') -match 'IsAdjacentWallContact' -and (Calls $type 'ExecuteWallStroke') -match 'IsAdjacentWallContact') 'handoff and controller continuity accept neighboring real wall facets rather than restarting at every collider seam'
$wallPlantOperands = (($type.Methods | Where-Object Name -eq 'TryFindWallPlant').Body.Instructions | Where-Object Operand | ForEach-Object { $_.Operand.ToString() }) -join "`n"
Assert ($wallPlantOperands -match '::nextWallPlantScan') 'adaptive patch rescans are throttled instead of running the full ray fan every rendered frame'
Assert ((Calls $type 'ExecuteBranchStroke') -match 'CanReleaseToCatch' -and (Calls $type 'ExecuteBranchStroke') -match 'IsReceivingHandPathClear') 'release cannot ignore the receiving hand path'
Assert ((Calls $type 'TryCatchCommittedBranch') -match 'IsForwardCatch' -and (Calls $type 'TryResolveBranchSurface') -match 'IsForwardCatch') 'both candidate catch surfaces and actual catch commands reject horizontal braking faces'
Assert ((Calls $type 'UpdateCommittedCatch') -match 'TryAutomaticWoodContact' -and (Calls $type 'UpdateCommittedCatch') -match 'ReleaseWallHand') 'missed catch can rescue real reachable wood and does not reset an old planted hand forward'
Assert ((Calls $type 'BeginBranchStroke') -match 'FindLocalBranchCatch') 'gaze-near real surfaces can replace missing approximate branch markers'
Assert ((Calls $type 'FindLocalBranchCatch') -match 'IsBranchTravelSurface') 'ordinary reachable wooden surfaces can support the next branching catch'
# Repeated transfers and climbing reset fixtures run against the compiled helpers.
foreach ($scale in @(0.5,1,2)) {
    foreach ($hz in @(72,90,120)) {
        $reach = 0.95*$scale
        $normal = [UnityEngine.Vector3]::new(1,0,0)
        $from = [UnityEngine.Vector3]::new(0.22,-0.6,0)*$scale
        $point = [UnityEngine.Vector3]::new(0,0.1,0)*$scale
        $stage = [StupidTemplate.Patches.ContactStroke]::SurfaceStagingTarget($from,$point,$normal,0.07*$scale)
        Assert ([Math]::Abs($stage.x-$from.x) -lt 0.00001) 'high reset stays outside old wall patch rather than approaching it diagonally'
        Assert ($stage.y -gt $from.y -and $stage.x -ge 0.069*$scale) 'high reset lifts with collision clearance before planting'
        Assert ([StupidTemplate.Patches.ContactStroke]::NeedsClimbingHandoff([UnityEngine.Vector3]::new(0.35,-0.72,0)*$scale,$zero,$up,$reach)) 'climbing initiates handoff with travel left before absolute reach exhaustion'
        Assert (![StupidTemplate.Patches.ContactStroke]::NeedsClimbingHandoff([UnityEngine.Vector3]::new(0.35,-0.15,0)*$scale,$zero,$up,$reach)) 'fresh high palm does not loop immediately into recovery'
        $head = [UnityEngine.Vector3]::new(0,4,0)*$scale
        for ($hop=0; $hop -lt 12; $hop++) {
            $releasedAt = 10.0+$hop*2
            $flight = 1.1
            $deadline = [StupidTemplate.Patches.ContactStroke]::BranchCatchDeadline($releasedAt,$flight)
            Assert ($deadline -gt $releasedAt+$flight -and $deadline -lt $releasedAt+$flight+0.3) 'each flight retains commitment through its expected arrival, not a push-start timeout'
            $launch = [UnityEngine.Vector3]::new(0,4,3)*$scale
            $palm = [StupidTemplate.Patches.ContactStroke]::PredictPosition($head,$launch,$gravity,0.45)-$up*(0.25*$scale)
            $catcher = $head+[UnityEngine.Vector3]::new(0,-0.3,0)*$scale
            for ($frame=0; $frame -lt [Math]::Ceiling(0.45*$hz); $frame++) {
                $movingHead = [StupidTemplate.Patches.ContactStroke]::PredictPosition($head,$launch,$gravity,($frame/$hz))
                $staging = [StupidTemplate.Patches.ContactStroke]::BranchStagingTarget($movingHead,$palm,$up,0.03*$scale,$reach,$scale)
                $catcher = [UnityEngine.Vector3]::MoveTowards($catcher,$staging,(6*$scale/$hz))
                Assert (($staging-$movingHead).magnitude -le $reach*0.90001) 'in-flight receiver has a legal preposition even before bark is reachable'
            }
            Assert (($catcher-($palm+$up*(0.09*$scale))).magnitude -lt 0.06*$scale) 'receiver remains staged at arrival through twelve synthetic consecutive transfers'
            $head = [StupidTemplate.Patches.ContactStroke]::PredictPosition($head,$launch,$gravity,0.45)
        }
    }
}
# In a minimal flat-wall model, alternate 24 confirmed high-palm handoffs.
# This is controller math only: there is no Unity collision, friction or jump gain.
foreach ($scale in @(0.5,1,2)) {
    foreach ($hz in @(72,90,120)) {
        foreach ($double in @($false,$true)) {
            $height = 0.0
            $activeRight = $true
            for ($stroke=0; $stroke -lt 24; $stroke++) {
                $normal = if ($double -and !$activeRight) { [UnityEngine.Vector3]::new(-1,0,0) } else { [UnityEngine.Vector3]::new(1,0,0) }
                $head = [UnityEngine.Vector3]::new(0,$height,0)
                $resolved = $head-$normal*(0.4*$scale)
                $initialHeight = $height
                for ($frame=0; $frame -lt [Math]::Ceiling(0.18*$hz); $frame++) {
                    $target = [StupidTemplate.Patches.ContactStroke]::WallPushCandidate($resolved,$normal,$up,5,$scale,(1.0/$hz),0)
                    $target = [StupidTemplate.Patches.ContactStroke]::ReachLimitedStroke($resolved,$target,$head,0.95*$scale)
                    $step = $resolved-$target
                    Assert ($step.y -gt 0 -and [Math]::Abs([UnityEngine.Vector3]::Dot($step,$normal)) -lt 0.00001) 'single/double climb preserves upward tangent sign without normal ejection over repeated strokes'
                    $head += $step
                    $height = $head.y
                }
                Assert ($height -gt $initialHeight) 'each of twenty-four ideal supported climb strokes gains height'
                Assert (![StupidTemplate.Patches.ContactStroke]::ShouldSwitchWallHand(0.1,$false)) 'missing receiver cannot authorize an ideal climb handoff'
                Assert ([StupidTemplate.Patches.ContactStroke]::ShouldSwitchWallHand(0.04,$true)) 'confirmed receiver permits the next alternating climb stroke'
                $activeRight = !$activeRight
            }
        }
    }
}
# Candidate budget is ranked across the entire list, not consumed by its first eight entries.
foreach ($reverse in @($false,$true)) {
    $candidates = New-Object 'UnityEngine.Vector3[]' 8
    $scores = New-Object 'System.Single[]' 8
    $count = 0
    $order = if ($reverse) { 20..1 } else { 1..20 }
    foreach ($i in $order) {
        $node = [UnityEngine.Vector3]::new(0,0,$i)
        $score = [StupidTemplate.Patches.ContactStroke]::BranchCandidateScore($zero,$node,$forward,1)
        $count = [StupidTemplate.Patches.ContactStroke]::InsertBranchCandidate($candidates,$scores,$count,$node,$score)
    }
    Assert ($count -eq 8) 'ranked branch candidate buffer has a fixed physics-query budget'
    for ($i=0; $i -lt 8; $i++) { Assert ([Math]::Abs($candidates[$i].z-($i+1)) -lt 0.00001) 'best nearby transfers are selected independently of offset list order' }
    Assert ([StupidTemplate.Patches.ContactStroke]::InsertBranchCandidate($candidates,$scores,$count,$candidates[0],0) -eq 8) 'duplicate node does not consume an extra candidate slot'
}
Assert ((Calls $type 'BeginBranchStroke') -match 'InsertBranchCandidate' -and (Calls $type 'BeginBranchStroke') -match 'BranchCandidateScore') 'production fallback ranks all nearby offsets before bounded physics planning'
Assert ((Calls $type 'UpdateCommittedCatch') -match 'PrepareBranchCatchHand' -and (Calls $type 'UpdateCommittedCatch') -match 'HasUpcomingBranchCatch') 'airborne controller retains staged receiver on viable flight instead of resetting it to XR'
Assert ((Calls $type 'PrepareBranchCatchHand') -match 'BranchStagingTarget') 'production catch staging uses tested reach-limited target'
Assert ((Calls $type 'StageWallPlant') -match 'SurfaceStagingTarget' -and (Calls $type 'StageWallPlant') -match 'IsPalmPathClear' -and (Calls $type 'StageWallPlant') -match 'TryPlaceBranchAcquisition') 'wall replant checks outside lift then bounded normal plant'
Assert ((Calls $type 'BuildWallStrokePose') -match 'StageWallPlant' -and (Calls $type 'RunWallContactStroke') -match 'NeedsClimbingHandoff') 'scaling handoff stages free palm early without changing wall counter-stroke math'
Assert ((Calls $type 'ExecuteBranchStroke') -match 'BranchCatchDeadline' -and (Calls $type 'CheckPhysicalBranchContact') -match 'HasCommittedBranchContact') 'release lifetime and destination-owned next support are compiled into controller'
$autoInstructions = @(($type.Methods | Where-Object Name -eq 'AutoBranch').Body.Instructions)
$earlyCatch = -1; $wallProbe = -1
for ($i=0; $i -lt $autoInstructions.Count; $i++) {
    if ($earlyCatch -lt 0 -and $autoInstructions[$i].Operand -and $autoInstructions[$i].Operand.ToString() -match '::UpdateCommittedCatch') { $earlyCatch=$i }
    if ($wallProbe -lt 0 -and $autoInstructions[$i].Operand -and $autoInstructions[$i].Operand.ToString() -match '::ExecuteDoubleWallStroke') { $wallProbe=$i }
}
Assert ($earlyCatch -ge 0 -and $wallProbe -gt $earlyCatch) 'released planned catch owns flight before double-wall and ground dispatch'
Assert ((Calls $type 'AutoBranch') -match 'get_HasReleasedBranchCatch') 'early catch ownership is gated on actual release, not an unstarted ground launch plan'
$releaseGateOperands = (($type.Methods | Where-Object Name -eq 'get_HasReleasedBranchCatch').Body.Instructions | Where-Object Operand | ForEach-Object { $_.Operand.ToString() }) -join "`n"
Assert ($releaseGateOperands -match '::plannedBranchCatch' -and $releaseGateOperands -match '::branchCatchDeadline') 'flight ownership requires both surface commitment and release-start deadline'
$autoOperands = ($autoInstructions | Where-Object Operand | ForEach-Object { $_.Operand.ToString() }) -join "`n"
Assert ($autoOperands -match '::doubleWallAxis') 'corridor probes retain actual wall axis without dependence on an active native palm'
Assert ($contactSource -match 'nextWallPlantScan\[index\]' -and $contactSource -match 'cachedWallPlant\[index\]') 'opposing walls keep independent per-palm replant caches'
Assert ((Calls $type 'UpdateCommittedCatch') -notmatch 'GetRealControllerWorldPos') 'failed airborne catch never overwrites a contact-safe withdrawal with XR tracking'
Assert ($physicalOperands -match '::automaticWoodCollider' -and $physicalOperands -match '::releasedWoodCollider') 'confirmed shortfall wood landing can own next stroke while departing source contact is ignored'
$gameDir = 'C:\Program Files (x86)\Steam\steamapps\common\Gorilla Tag'
if (Test-Path (Join-Path $gameDir 'Gorilla Tag_Data\Managed\Assembly-CSharp.dll')) {
    $game = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $gameDir 'Gorilla Tag_Data\Managed\Assembly-CSharp.dll'))
    $nativeHand = $game.MainModule.GetType('GorillaLocomotion.GTPlayer/HandState')
    $nativePlayer = $game.MainModule.GetType('GorillaLocomotion.GTPlayer')
    $first = $nativeHand.Methods | Where-Object Name -eq 'FirstIteration'
    Assert ($first.Parameters.Count -eq 3 -and $first.Parameters[0].ParameterType.FullName -eq 'UnityEngine.Vector3&') 'installed native hand-consumption hook signature matches'
    Assert ($nativeHand.IsValueType) 'hook expects the installed value-type HandState'
    Assert ((Calls $nativeHand 'FirstIteration') -match 'GetCurrentHandPosition' -and (Calls $nativeHand 'FinalizeHandPosition') -match 'GetCurrentHandPosition') 'installed native solver consumes controller input for cast and finalization'
    foreach ($name in @('ApplyNativeScaleAdjustment','ExtraVelMultiplier')) {
        Assert (@($nativePlayer.Methods | Where-Object Name -eq $name).Count -eq 1) "installed native gain helper $name matches read-only reflection adapter"
    }
    Assert ((Calls $nativePlayer 'StoreVelocities') -match 'GTVector3Extensions::Average') 'native jump gain depends on averaged rig velocity, not prefix-only head motion'
    $nativeLate = $nativePlayer.Methods | Where-Object Name -eq 'LateUpdate'
    $nativeLateOperands = ($nativeLate.Body.Instructions | Where-Object Operand | ForEach-Object { $_.Operand.ToString() }) -join "`n"
    Assert ($nativeLateOperands -match '::averagedVelocity' -and $nativeLateOperands -match '::get_jumpMultiplier' -and $nativeLateOperands -match '::get_siJumpMultiplier') 'installed solver still contains the averaged native jump-gain path motivating compensation'
    $shrink = $nativePlayer.Methods | Where-Object Name -eq 'MaxSphereSizeForNoOverlap'
    Assert (@($shrink.Body.Instructions | Where-Object { $_.OpCode.Name -eq 'ldc.r4' -and [Math]::Abs([double]$_.Operand-0.995) -lt 0.000001 }).Count -gt 0) 'installed collision sphere shrink motivating cast tolerance is present'
    foreach ($name in @('stuckHandsCheckFixedUpdate','stuckHandsCheckLateUpdate')) {
        Assert (@($nativePlayer.Methods | Where-Object Name -eq $name).Count -eq 1) "installed native stuck policy method $name exists"
    }
    $stuck = Calls $nativePlayer 'stuckHandsCheckFixedUpdate'
    Assert ($stuck -match 'GetCurrentHandPosition' -and $stuck -match 'get_LeftValid' -and $stuck -match 'get_RightValid' -and $stuck -match 'Raycast') 'recheck retains installed native tracking and obstruction checks'
    $fixedOperands = (($nativePlayer.Methods | Where-Object Name -eq 'stuckHandsCheckFixedUpdate').Body.Instructions | Where-Object Operand | ForEach-Object { $_.Operand.ToString() }) -join "`n"
    Assert ($fixedOperands -match '::unStickDistance') 'recheck retains the actual native separation threshold'
    $finalize = $nativeHand.Methods | Where-Object Name -eq 'FinalizeHandPosition'
    Assert ($finalize.Parameters.Count -eq 0) 'installed finalization hook signature matches'
    $lateStuck = $nativePlayer.Methods | Where-Object Name -eq 'stuckHandsCheckLateUpdate'
    Assert ($lateStuck.Parameters.Count -eq 2 -and $lateStuck.Parameters[0].ParameterType.FullName -eq 'UnityEngine.Vector3&') 'installed late stuck hook signature matches'
    $game.Dispose()
}
# Gameplay report 2026-10-12, seq 16100: one-frame catch erased its plan;
# seq 16114/16116: passive reacquisition produced large zero-intent corrections.
Assert ((Calls $type 'CheckPhysicalBranchContact') -match 'IsSupportSettled') 'one-frame destination contact cannot erase the pending catch plan'
Assert ((Calls $type 'SetHandPlacement') -match 'LimitPassiveAcquisition') 'zero-intent free-palm reaches use first-hit bounds at final placement'
Assert ((Calls $type 'LimitPassiveAcquisition') -match 'CheckSphere' -and (Calls $type 'LimitPassiveAcquisition') -match 'SphereCast' -and (Calls $type 'LimitPassiveAcquisition') -match 'AcquisitionTarget') 'passive acquisition rejects overlaps and caps correction at first geometry hit'
Assert ((Calls $type 'ApplySolverHandCommand') -match 'SupportContactTarget') 'consumption-time idle support uses contact-aware native rig-follow input'
$strokeType = $asm.MainModule.GetType('StupidTemplate.Patches.ContactStroke')
Assert ((Calls $strokeType 'SupportContactTarget') -match 'SupportTrackingOffset' -and (Calls $strokeType 'SupportContactTarget') -match 'HoldContactTarget') 'contact-aware hold retains bounded drift and cast-entry helpers'
$trackingOperands = (($type.Methods | Where-Object Name -eq 'SetHandPlacement').Body.Instructions | Where-Object Operand | ForEach-Object { $_.Operand.ToString() }) -join "`n"
Assert ($trackingOperands -match '::trackingSupport') 'idle hold ownership reaches delivered solver command'
Assert ((Calls $type 'IsAdjacentWallContact') -match 'IsCompatibleWallContact') 'shared tree collider cannot bypass opposing-face validation in double walls'
$poseOperands = (($type.Methods | Where-Object Name -eq 'BuildWallStrokePose').Body.Instructions | Where-Object Operand | ForEach-Object { $_.Operand.ToString() }) -join "`n"
Assert ($poseOperands -match 'climbing') 'ordinary wall reset is explicitly isolated from staged climbing reset'
Assert ($contactSource -match 'if \(climbing && pushing && !hand.isColliding' -and $contactSource -match 'bool projected = climbing && pushing && confirmed') 'adaptive plant and shortened facet search cannot run on ordinary wall path'
Assert ($contactSource -match 'if \(climbing && confirmed\)') 'ordinary failed projection withdraws on baseline path instead of new stationary hold'
Assert ($contactSource -match 'settlingBranchCollider == hand.lastHitInfo.collider && settlingBranchRight == isRight' -and $contactSource -match 'branchSupportElapsed = 0f;') 'landing confirmation is tied to the same palm/patch and resets on post-solver loss'
Assert ($trackingOperands -match '::rightControllerSecondaryButton') 'passive final-placement bounds apply only during active locomotion'
foreach ($scale in @(0.5,1,2)) {
    $normal = [UnityEngine.Vector3]::new(1,0,0)
    Assert ([StupidTemplate.Patches.ContactStroke]::IsCompatibleWallContact($true,$zero,$normal,$normal,$scale)) 'same mesh same wall face remains usable'
    Assert (![StupidTemplate.Patches.ContactStroke]::IsCompatibleWallContact($true,$zero,($normal*-1),$normal,$scale)) 'opposite wall face on same collider cannot falsely confirm handoff'
    Assert (![StupidTemplate.Patches.ContactStroke]::IsCompatibleWallContact($false,([UnityEngine.Vector3]::new(0,0,0.8)*$scale),$normal,$normal,$scale)) 'distant unrelated wall cannot confirm local handoff'
    Assert ([StupidTemplate.Patches.ContactStroke]::IsCompatibleWallContact($false,([UnityEngine.Vector3]::new(0,0,0.2)*$scale),$normal,$normal,$scale)) 'nearby compatible mesh seam remains usable for climbing'
    foreach ($hz in @(72,90,120)) {
        # Exact incoming velocity/normal from the report plus level/rest fixtures.
        foreach ($motion in @([UnityEngine.Vector3]::new(-1.46,-5.235,3.361),[UnityEngine.Vector3]::new(0,0,3),$zero)) {
            $drift = $motion*($scale/$hz)
            $offset = [StupidTemplate.Patches.ContactStroke]::SupportTrackingOffset($drift,$scale,(1.0/$hz))
            Assert (($offset-$drift).magnitude -lt 0.00001) 'ordinary native falling/level/rest drift is preserved for idle support'
            $palm = [UnityEngine.Vector3]::new(-37.705,2.588,-68.898)*$scale
            $n = [UnityEngine.Vector3]::new(-0.183,0.981,0.069).normalized
            $held = [StupidTemplate.Patches.ContactStroke]::HoldContactTarget($palm,$n,0.03*$scale,$scale)
            $applied = $held+$offset
            $correction = $palm-$applied
            Assert (($drift+$correction-($palm-$held)).magnitude -lt 0.00002) 'analytic sticky support cancels incoming drift, leaving only bounded normal cast entry'
            Assert (($applied-$palm).magnitude -le 14*$scale/$hz+0.002*$scale) 'idle support tracking is bounded without synthesizing a launch stroke'
        }
        $teleport = [StupidTemplate.Patches.ContactStroke]::SupportTrackingOffset([UnityEngine.Vector3]::new(2,0,0)*$scale,$scale,(1.0/$hz))
        Assert ($teleport.sqrMagnitude -eq 0) 'teleport-sized drift never becomes a planted pull'
        $goal = [UnityEngine.Vector3]::new(0,-0.6,0.32)*$scale
        $limited = [StupidTemplate.Patches.ContactStroke]::AcquisitionTarget($zero,$goal,6*$scale,(1.0/$hz),0.004*$scale,0.001*$scale)
        Assert ($limited.magnitude -le 0.005001*$scale) 'reported passive mesh reach cannot create a 15cm first-contact correction'
    }
}
# Session 20261012T194906808Z: SmallTree side support repeatedly lost contact
# while idle rig-follow included an OUTWARD bark-normal component. Use the exact
# reported drift/normal samples, plus opposite corridor faces and refresh/scales.
foreach ($scale in @(0.5,1,2)) {
    foreach ($hz in @(72,90,120)) {
        $dt = [single](1.0/$hz)
        foreach ($fixture in @(
            @{ n=[UnityEngine.Vector3]::new(-0.724,0.002,0.690); drift=[UnityEngine.Vector3]::new(0.013,0.041,0.008) },
            @{ n=[UnityEngine.Vector3]::new(-0.724,-0.041,0.688); drift=[UnityEngine.Vector3]::new(0.016,-0.088,0.020) },
            @{ n=[UnityEngine.Vector3]::new(1,0,0); drift=[UnityEngine.Vector3]::new(0.03,-0.08,0.02) },
            @{ n=[UnityEngine.Vector3]::new(-1,0,0); drift=[UnityEngine.Vector3]::new(-0.03,-0.08,0.02) },
            @{ n=$up; drift=[UnityEngine.Vector3]::new(0.02,-0.08,0.01) },
            @{ n=$up; drift=[UnityEngine.Vector3]::new(0,0.06,0) }
        )) {
            $n = $fixture.n.normalized
            $drift = $fixture.drift * ($scale*72/$hz)
            $palm = [UnityEngine.Vector3]::new(-45.702,3.780,-78.304)*$scale
            $radius = [single](0.03*$scale)
            $bounded = [StupidTemplate.Patches.ContactStroke]::SupportTrackingOffset($drift,$scale,$dt)
            $held = [StupidTemplate.Patches.ContactStroke]::SupportContactTarget($palm,$n,$drift,$radius,$scale,$dt)
            $entry = [StupidTemplate.Patches.ContactStroke]::ContactCompression($radius,$scale)
            Assert ([UnityEngine.Vector3]::Dot(($held-$palm),$n) -le 0.00001) 'idle side/top/corridor support never withdraws from bark because of rig drift'
            $tangent = [UnityEngine.Vector3]::ProjectOnPlane(($held-$palm),$n)
            Assert (($tangent-[UnityEngine.Vector3]::ProjectOnPlane($bounded,$n)).magnitude -lt 0.00003) 'fall-arrest tangent component remains intact without inventing a launch stroke'
            $expectedNormal = [Math]::Min([single]0,[UnityEngine.Vector3]::Dot($bounded,$n))-$entry
            Assert ([Math]::Abs([UnityEngine.Vector3]::Dot(($held-$palm),$n)-$expectedNormal) -lt 0.00003) 'into-support drift is preserved and outward drift is replaced only by capped cast entry'
            Assert (($held-$palm).magnitude -le 14*$scale/$hz+0.002*$scale+0.00003) 'contact-aware hold remains within existing drift and compression budget'
        }
    }
    $reportGaze = [UnityEngine.Vector3]::new(0.201,0.706,0.679).normalized
    Assert (![StupidTemplate.Patches.ContactStroke]::IsUsefulReplant($zero,$zero,$reportGaze,$scale)) 'same patch cannot falsely complete local replant'
    Assert (![StupidTemplate.Patches.ContactStroke]::IsUsefulReplant($zero,($reportGaze*(-0.18*$scale)),$reportGaze,$scale)) 'behind-gaze patch cannot move support ownership backwards'
    Assert ([StupidTemplate.Patches.ContactStroke]::IsUsefulReplant($zero,($reportGaze*(0.18*$scale)),$reportGaze,$scale)) 'verified forward local patch is eligible for bounded replant'
}
$replantOperands = (($type.Methods | Where-Object Name -eq 'TryReplantBranchSupport').Body.Instructions | Where-Object Operand | ForEach-Object { $_.Operand.ToString() }) -join "`n"
Assert ((Calls $type 'TryReplantBranchSupport') -match 'IsUsefulReplant' -and $replantOperands -match '::wasColliding') 'replant handoff requires previous native contact plus actual gaze-directed patch progress'
Assert ($replantOperands -match '::nextBranchReplantScan' -and $replantOperands -match '::branchReplantTargetValid') 'bounded replant scan caches receiver target without resetting it between scan ticks'
Assert ($contactSource -match 'Time.time - branchReplantStarted > 0.35f' -and $contactSource -match 'nextBranchPlanRetry = Time.time \+ 0.15f') 'local no-catch recovery has bounded acquisition and planning retry intervals'
Assert ($physicalOperands -match '::settlingBranchRight') 'physical support selection preserves current settled palm rather than alternating on incidental touches'
$beginOperands = (($type.Methods | Where-Object Name -eq 'BeginBranchStroke').Body.Instructions | Where-Object Operand | ForEach-Object { $_.Operand.ToString() }) -join "`n"
Assert ($beginOperands -match '::branchNeedsReplant' -and $beginOperands -match '::branchReplantStarted') 'failed route planning enters local replant rather than only commanding an indefinite idle hold'
Assert ($contactSource -match 'if \(climbing && !retained\) wallActiveRight = !active;') 'unsupported climbing recovery retries the other palm without changing ordinary wall ownership'
# Flow repair: preserve normal strokes, bound formerly endless handoffs and
# require actual receiving contact for corner/ledge and red-wall skim changes.
Assert ((Calls $type 'TryPlanBranchCatch') -match 'BranchTransferScore') 'transfer planner ranks feasible arcs by requested pace rather than minimum speed'
Assert ((Calls $type 'BeginBranchStroke') -match 'BranchHandoffAvailable') 'nearby handoff cannot monopolize support indefinitely'
Assert ((Calls $type 'ExecuteBranchStroke') -match 'NeedsBranchReplant') 'branch stroke replants before its supporting palm reaches exhaustion'
Assert ((Calls $type 'ExecuteWallStroke') -match 'ProbeWallObstacle' -and (Calls $type 'ExecuteWallStroke') -match 'ContinueWallManeuver') 'ordinary wall execution observes obstacles and owns its checked local maneuver'
Assert ((Calls $type 'AutoBranch') -match 'ContinueWallManeuver') 'in-progress ledge/corner maneuver survives early branch/ground dispatch'
Assert ((Calls $type 'ProbeWallObstacle') -match 'SphereCast' -and (Calls $type 'ProbeWallObstacle') -match 'IsWallManeuverPatch' -and (Calls $type 'ProbeWallObstacle') -match 'IsPalmPathClear') 'wall proposals require body obstacle observation, useful actual mesh and checked hand route'
Assert ((Calls $type 'ContinueWallManeuver') -match 'WallManeuverExpired' -and (Calls $type 'ContinueWallManeuver') -match 'TryVerifiedStrokeStep' -and (Calls $type 'ContinueWallManeuver') -match 'IsFlightCorridorClear') 'wall maneuvers have finite acquisition and verified contact-only top pulls'
$wallManeuverOperands = (($type.Methods | Where-Object Name -eq 'ContinueWallManeuver').Body.Instructions | Where-Object Operand | ForEach-Object { $_.Operand.ToString() }) -join "`n"
Assert ($wallManeuverOperands -match '::isColliding' -and $wallManeuverOperands -match '::wasColliding') 'corner handoff and ledge pull require sustained native receiver contact'
Assert ((Calls $type 'RunWallContactStroke') -match 'CanHandoffWallSkim' -and (Calls $type 'RunWallContactStroke') -match 'StageWallPlant') 'slip slap prepositions the free palm and only alternates on real contact'
Assert ((Calls $type 'ExecuteDoubleWallStroke') -notmatch 'ProbeWallObstacle|ContinueWallManeuver') 'single-wall obstacle search cannot hijack accepted double-wall motion'
Assert ((Calls $type 'BuildGroundStrokePose') -notmatch 'WallObstaclePace|ContinueWallManeuver|NeedsBranchReplant') 'ground stroke stays isolated from wall and branch tuning'
foreach ($scale in @(0.5,1,2)) {
    $forward = [UnityEngine.Vector3]::new(0,0,1)
    $side = [UnityEngine.Vector3]::new(1,0,0)
    $near = [StupidTemplate.Patches.ContactStroke]::WallObstaclePace(0.12*$scale,$scale)
    $far = [StupidTemplate.Patches.ContactStroke]::WallObstaclePace(0.65*$scale,$scale)
    Assert ([Math]::Abs($near-0.35) -lt 0.00001 -and [Math]::Abs($far-1) -lt 0.00001) 'only close geometry reduces requested wall stroke pace'
    $lastPace = [single]0
    foreach ($clearance in @(0,0.12,0.25,0.4,0.65,2)) {
        $pace = [StupidTemplate.Patches.ContactStroke]::WallObstaclePace($clearance*$scale,$scale)
        Assert ($pace -ge [single]0.35 -and $pace -le [single]1 -and $pace -ge $lastPace) 'obstacle pace is bounded and monotonic at every player scale'
        $lastPace = $pace
    }
    Assert ([StupidTemplate.Patches.ContactStroke]::IsWallManeuverPatch($zero,($forward*(0.3*$scale)),$side,$forward,$scale)) 'around-point side patch makes useful progress'
    Assert ([StupidTemplate.Patches.ContactStroke]::IsWallManeuverPatch($zero,([UnityEngine.Vector3]::new(0,0.4,0.3)*$scale),$up,$forward,$scale)) 'reachable top patch is eligible for checked ledge pull'
    Assert (![StupidTemplate.Patches.ContactStroke]::IsWallManeuverPatch($zero,$zero,$side,$forward,$scale)) 'same patch cannot fake a corner handoff'
    Assert (![StupidTemplate.Patches.ContactStroke]::IsWallManeuverPatch($zero,($forward*(-0.3*$scale)),$side,$forward,$scale)) 'behind-travel wall patch cannot steal the maneuver'
    Assert (![StupidTemplate.Patches.ContactStroke]::IsWallManeuverPatch($zero,($forward*(0.3*$scale)),($up*-1),$forward,$scale)) 'underside cannot pretend to be top leverage'
    Assert (![StupidTemplate.Patches.ContactStroke]::IsWallManeuverPatch($zero,($forward*(1.2*$scale)),$side,$forward,$scale)) 'distant wall cannot count as a local pinch patch'
    $preferred = [single](6*$scale)
    Assert ([StupidTemplate.Patches.ContactStroke]::BranchTransferScore($preferred,0.4,$preferred) -lt [StupidTemplate.Patches.ContactStroke]::BranchTransferScore(2*$scale,0.8,$preferred)) 'requested feasible pace outranks a crawling transfer'
    Assert ([StupidTemplate.Patches.ContactStroke]::BranchTransferScore($preferred,0.3,$preferred) -lt [StupidTemplate.Patches.ContactStroke]::BranchTransferScore($preferred,0.9,$preferred)) 'equal-speed planning favors the shorter feasible flight'
    foreach ($hz in @(72,90,120)) {
        $dt = [single](1.0/$hz)
        $reach = [single](0.95*$scale)
        $palm = $forward*(-0.91*$reach)
        Assert ([StupidTemplate.Patches.ContactStroke]::NeedsBranchReplant($palm,$zero,$forward,$reach)) 'exhausting trailing support requests replant before reach freezes the arm'
        Assert (![StupidTemplate.Patches.ContactStroke]::NeedsBranchReplant(($forward*(-0.5*$reach)),$zero,$forward,$reach)) 'mid-reach branch palm keeps its accepted stroke'
        Assert (![StupidTemplate.Patches.ContactStroke]::NeedsBranchReplant(($forward*(0.95*$reach)),$zero,$forward,$reach)) 'forward palm with useful downstroke room does not unnecessarily stop'
        for ($i=0; $i -le [Math]::Ceiling(0.6*$hz); $i++) {
            $elapsed = [single]($i*$dt)
            Assert ([StupidTemplate.Patches.ContactStroke]::BranchHandoffAvailable($elapsed,$false) -eq ($elapsed -lt [single]0.32)) 'unconfirmed branch acquisition stops at its finite budget'
            Assert ([StupidTemplate.Patches.ContactStroke]::BranchHandoffAvailable($elapsed,$true)) 'actual destination support wins over acquisition timeout'
            Assert ([StupidTemplate.Patches.ContactStroke]::WallManeuverExpired($elapsed) -eq ($elapsed -ge [single]0.45)) 'corner acquisition has a refresh-independent timeout'
        }
        foreach ($red in @($false,$true)) {
            foreach ($sliding in @($false,$true)) {
                foreach ($current in @($false,$true)) {
                    foreach ($previous in @($false,$true)) {
                        foreach ($time in @(0.04,0.08)) {
                            $ready = [StupidTemplate.Patches.ContactStroke]::CanHandoffWallSkim($red,$sliding,$time,$current,$previous)
                            Assert ($ready -eq ($red -and $sliding -and $time -ge 0.06 -and $current -and $previous)) 'skim cannot alternate on ordinary slippery material or one-frame receiver touch'
                        }
                    }
                }
            }
        }
        $full = [StupidTemplate.Patches.ContactStroke]::WallPushCandidate($zero,$side,($forward+$up*0.5),8,$scale,$dt,0)
        $slowed = [StupidTemplate.Patches.ContactStroke]::WallPushCandidate($zero,$side,($forward+$up*0.5),8*$near,$scale,$dt,0)
        Assert ($slowed.magnitude -lt $full.magnitude -and [UnityEngine.Vector3]::Dot($slowed.normalized,$full.normalized) -gt 0.99999) 'slowing a wall stroke never turns it into backward or deep-normal propulsion'
    }
}
# Report 20261013T004003419Z, seq 26950..27137: same log alternated
# settling and wall acquisition with 0.28..0.83m spare reach. Native FixedUpdate
# tests XR poses before the mod's input; Finalize reads a translated child pose.
Assert ((Calls $menu 'BeforeHandFinalize') -match 'FinalizeSolverHandCommand') 'native second cast replays the safety-checked consumed palm'
Assert ((Calls $menu 'BeforeStuckHandsCheck') -match 'RecheckControlledHandStuckState') 'stale fixed-update flags are reevaluated before native contact clearing'
$hookOperands = (($menu.Methods | Where-Object Name -eq 'ApplyHarmonyPatches').Body.Instructions | Where-Object Operand | ForEach-Object { $_.Operand.ToString() }) -join "`n"
Assert ($hookOperands -match 'FinalizeHandPosition' -and $hookOperands -match 'stuckHandsCheckLateUpdate') 'both additional native hooks are registered in the delivered assembly'
$finalOperands = (($type.Methods | Where-Object Name -eq 'FinalizeSolverHandCommand').Body.Instructions | Where-Object Operand | ForEach-Object { $_.Operand.ToString() }) -join "`n"
Assert ($finalOperands -match '::consumedPalm' -and $finalOperands -match '::consumed' -and $finalOperands -match '::autoContactActive') 'final cast uses the exact consumed command and is disabled outside activation'
Assert ((Calls $type 'FinalizeSolverHandCommand') -match 'SolverControllerPosition' -and (Calls $type 'FinalizeSolverHandCommand') -notmatch 'SupportContactTarget|BranchPushCandidate|ApplySolverHandCommand') 'second cast neither repeats rig drift nor requests a second launch step'
Assert ((Calls $type 'RecheckControlledHandStuckState') -match 'MethodBase::Invoke' -and (Calls $type 'RecheckControlledHandStuckState') -match 'FieldInfo::SetValue') 'native stuck policy runs and uncontrolled-hand flags are restored'
Assert ((Calls $type 'BeginBranchStroke') -match 'RecoverIdleBranchSupport' -and (Calls $type 'RecoverIdleBranchSupport') -match 'BranchIdleExpired') 'report stall uses a bounded production idle watchdog'
Assert ((Calls $type 'RecoverIdleBranchSupport') -match 'HasBranchIdleProgress') 'idle watchdog measures gaze-directed rig travel, not headset bob or backward drift'
$clearOperands = (($type.Methods | Where-Object Name -eq 'ClearBranchCommitment').Body.Instructions | Where-Object Operand | ForEach-Object { $_.Operand.ToString() }) -join "`n"
Assert ($clearOperands -match '::branchIdleReleasing' -and $clearOperands -match '::branchIdleReleaseUntil') 'disabling branches clears pending idle withdrawal and cooldown'
Assert ((Calls $type 'ContinueBranchIdleRecovery') -match 'ReleaseWallHand') 'watchdog clears idle ownership through normal hand withdrawal, never body motion'
Assert ((Calls $type 'CheckPhysicalBranchContact') -match 'IsIdleBranchCoolingDown' -and (Calls $type 'TryAutomaticWoodContact') -match 'IsIdleBranchCoolingDown' -and (Calls $type 'TryAcquireStandingBranch') -match 'IsIdleBranchCoolingDown') 'all branch acquisition paths respect the local failed-patch cooldown'
Assert ((Calls $type 'AutoBranch') -match 'ContinueBranchIdleRecovery' -and (Calls $type 'AutoBranch') -match 'ClearGroundTransition') 'active dispatch releases stalled hands and gives actual wood precedence over old wall reach'
Assert ((Calls $type 'RefreshBranchIntent') -match 'IsCurrentBranchGaze' -and (Calls $type 'ExecuteBranchStroke') -match 'IsCurrentBranchGaze') 'steer planning and execution both gate stale gaze on every contacted frame'
Assert ((Calls $type 'RefreshBranchIntent') -match 'get_HasReleasedBranchCatch') 'only actually released flight retains an old commitment after gaze changes'
Assert ($beginOperands -notmatch '::landedBranchTime') 'native settling is not followed by an extra post-landing animation delay'
foreach ($scale in @(0.5,1,2)) {
    Assert (![StupidTemplate.Patches.ContactStroke]::HasBranchIdleProgress($zero,([UnityEngine.Vector3]::new(0,-0.2,0)*$scale),$forward,$scale)) 'falling alone cannot reset level-gaze idle budget'
    Assert (![StupidTemplate.Patches.ContactStroke]::HasBranchIdleProgress($zero,($forward*(-0.2*$scale)),$forward,$scale)) 'backward body drift cannot reset idle budget'
    Assert ([StupidTemplate.Patches.ContactStroke]::HasBranchIdleProgress($zero,($forward*(0.05*$scale)),$forward,$scale)) 'real gaze-directed body travel resets idle budget'
    foreach ($hz in @(72,90,120)) {
        [single]$dt = 1.0/$hz
        $elapsed = [single]0
        $settledAt = 0
        for ($frame=1; $frame -le 12; $frame++) {
            $elapsed += $dt
            if (!$settledAt -and [StupidTemplate.Patches.ContactStroke]::IsSupportSettled($true,$true,$elapsed)) { $settledAt=$frame }
        }
        Assert ($settledAt*$dt -ge 0.035 -and $settledAt*$dt -lt 0.035+$dt+0.00001) 'stable real support settles in 35ms plus one frame, not repeatedly resetting'
        $desired = [UnityEngine.Vector3]::new(-0.075,0.594,-0.801).normalized * (6.8*$scale)
        $stroke = $zero
        $fullAt = 0
        for ($frame=1; $frame -le 16; $frame++) {
            $previous = $stroke
            $stroke = [StupidTemplate.Patches.ContactStroke]::BranchStrokeVelocity($desired,$previous,1.25,($frame*$dt),$scale,$dt)
            Assert (($stroke-$previous).magnitude -le 65*$scale*$dt+0.00002) 'prompt hit keeps the existing acceleration bound'
            Assert ([UnityEngine.Vector3]::Dot($stroke.normalized,$desired.normalized) -gt 0.99999) 'report-gaze prompt stroke never rotates toward the old launch'
            if (!$fullAt -and ($stroke-$desired*1.04).magnitude -lt 0.0001) { $fullAt=$frame }
        }
        Assert ($fullAt*$dt -le 0.14) 'representative human swing stroke reaches full command within 140ms at every refresh/scale'
        $expiredAt=0
        for ($frame=0; $frame -le [Math]::Ceiling(0.7*$hz); $frame++) {
            $elapsed=[single]($frame*$dt)
            $expired=[StupidTemplate.Patches.ContactStroke]::BranchIdleExpired($elapsed)
            Assert ($expired -eq ($elapsed -ge [single]0.65)) 'same-patch idle budget expires independently of refresh rate'
            if (!$expiredAt -and $expired) { $expiredAt=$frame }
        }
        Assert ($expiredAt*$dt -ge 0.65 -and $expiredAt*$dt -lt 0.65+$dt+0.00001) 'reported multisecond pinning is bounded by normal release policy'
        $palm=[UnityEngine.Vector3]::new(-58.607,3.468,-62.509)*$scale
        $n=[UnityEngine.Vector3]::new(0.975,0,0.220).normalized
        $drift=[UnityEngine.Vector3]::new(-0.023,0.003,0.002)*$scale
        $consumed=[StupidTemplate.Patches.ContactStroke]::SupportContactTarget($palm,$n,$drift,0.03*$scale,$scale,$dt)
        # Restore a child controller after native body correction, then reconstruct
        # exactly the palm the game reads. No Unity transform is faked in this fixture.
        $offset=[UnityEngine.Vector3]::new(0.02,-0.01,0.04)
        $rotation=[UnityEngine.Quaternion]::new(0,0.7071068,0,0.7071068)
        $controller=[StupidTemplate.Patches.ContactStroke]::SolverControllerPosition($consumed,$rotation,$offset,$scale)
        $bodyCorrection=[UnityEngine.Vector3]::new(0.064,0.001,0.036)*$scale
        $translated=$controller+$bodyCorrection
        $restored=[StupidTemplate.Patches.ContactStroke]::SolverControllerPosition($consumed,$rotation,$offset,$scale)
        Assert (($restored+$rotation*($offset*$scale)-$consumed).magnitude -lt 0.00002) 'rotated scaled hand offset reconstructs exact consumed palm at finalization'
        Assert (($translated-$restored-$bodyCorrection).magnitude -lt 0.00002) 'report body correction cannot contaminate the final world-palm command'
        $outward=[UnityEngine.Vector3]::Dot(($restored+$rotation*($offset*$scale)-$palm),$n)
        Assert ($outward -le 0.00002) 'report holding command stays into support after finalization, not outward due to body translation'
    }
}
$oldGaze=[UnityEngine.Vector3]::new(-0.541,0.099,-0.835).normalized
$newGaze=[UnityEngine.Vector3]::new(-0.075,0.594,-0.801).normalized
Assert (![StupidTemplate.Patches.ContactStroke]::IsCurrentBranchGaze($oldGaze,$newGaze)) 'reported gaze turn rejects old contacted push immediately'
Assert ([StupidTemplate.Patches.ContactStroke]::IsCurrentBranchGaze($newGaze,$newGaze)) 'unchanged gaze does not cancel a useful hit'
Assert (![StupidTemplate.Patches.ContactStroke]::IsCurrentBranchGaze($zero,$newGaze)) 'missing cached heading cannot authorize a hit'
Assert (![StupidTemplate.Patches.ContactStroke]::IsUsefulBranchContact([UnityEngine.Vector3]::new(0.975,0,0.220),$newGaze)) 'report log face opposes gaze: refuse sideways projection rather than fabricate a launch'
# Report 20261013T012846180Z: actual SmallTree support with useful gaze never
# issued a stroke because the old controller required a receiving branch.
# The requested behavior is now a destination-independent hit, not a no-fall route.
$startDirectCalls = Calls $type 'TryStartDirectBranchHit'
$executeDirectCalls = Calls $type 'ExecuteDirectBranchHit'
Assert ($startDirectCalls -match 'TryDirectBranchLaunch' -and $startDirectCalls -notmatch 'SettleBranchSupport|TryPlanBranchCatch|TryCatchCommittedBranch') 'direct hit starts from contact without settling or handoff gates'
Assert ((Calls $type 'BeginBranchStroke') -match 'TryStartDirectBranchHit' -and (Calls $type 'StartBranchTopPull') -match 'TryStartDirectBranchHit' -and (Calls $type 'ExecuteBranchStroke') -match 'ExecuteDirectBranchHit') 'ordinary and real wrap-top branch entry/execution paths share the direct controller'
Assert ($contactSource -match '(?s)Only the supporting palm owns propulsion.*?contactTravelIntent = Vector3.zero;.*?contactTransferPush = false;.*?ReleaseWallHand\(!right, gaze, scale\);') 'non-supporting palm returns as passive acquisition without a second launch intent'
Assert ($executeDirectCalls -match 'TryDirectBranchLaunch' -and $executeDirectCalls -match 'DirectBranchStrokeVelocity' -and $executeDirectCalls -notmatch 'TryPlanBranchCatch|GetGazeTargetedBranch') 'every contacted direct frame uses live gaze rather than a catch marker'
Assert ($executeDirectCalls -match 'TryVerifiedStrokeStep' -and $executeDirectCalls -match 'ReachLimitedStroke' -and $executeDirectCalls -match 'BranchPushTarget' -and $executeDirectCalls -match 'BranchContactTarget') 'direct stroke retains mesh, native reach and full launch safety'
Assert ($executeDirectCalls -match 'DirectBranchReleaseReady' -and $executeDirectCalls -match 'ReleaseWallHand') 'direct hit releases on actual directed travel without a receiving-surface requirement'
$directOperands = (($type.Methods | Where-Object Name -eq 'ExecuteDirectBranchHit').Body.Instructions | Where-Object Operand | ForEach-Object { $_.Operand.ToString() }) -join "`n"
Assert ($directOperands -match '::isColliding' -and $directOperands -match '::observedContactVelocity' -and $directOperands -match '::observedDepartureVelocity' -and $directOperands -match '::releasedWoodUntil') 'direct path uses observed contact/motion and prevents immediate source recatch'
foreach ($name in @('ClearBranchCommitment','ResetContactStrokes')) {
    $ops = (($type.Methods | Where-Object Name -eq $name).Body.Instructions | Where-Object Operand | ForEach-Object { $_.Operand.ToString() }) -join "`n"
    Assert ($ops -match '::directBranchHit' -and $ops -match '::nextDirectBranchRetry') 'disable and reactivation clear direct state and failed-attempt cooldown'
}
$dispatch = @(($type.Methods | Where-Object Name -eq 'AutoBranch').Body.Instructions)
$directAt = -1; $pathAt = -1; $maneuverAt = -1
for ($i=0; $i -lt $dispatch.Count; $i++) {
    $op = if ($dispatch[$i].Operand) { $dispatch[$i].Operand.ToString() } else { '' }
    if ($directAt -lt 0 -and $op -match '::TryStartDirectBranchHit') { $directAt = $i }
    if ($pathAt -lt 0 -and $op -match '::UpdateBranchPathVisualizer') { $pathAt = $i }
    if ($maneuverAt -lt 0 -and $op -match '::ContinueWallManeuver') { $maneuverAt = $i }
}
Assert ($directAt -ge 0 -and $pathAt -gt $directAt -and $maneuverAt -gt $directAt) 'native-contact direct dispatch precedes visualization and wall ownership'
$reportNormal = [UnityEngine.Vector3]::new(-0.898,0.403,-0.175).normalized
$reportLook = [UnityEngine.Vector3]::new(-0.078,0.562,0.824).normalized
foreach ($scale in @(0.5,1,2)) {
    foreach ($hz in @(72,90,120)) {
        [single]$dt = 1.0/$hz
        foreach ($fixture in @(
            @{ n=$reportNormal; gaze=$reportLook },
            @{ n=$up; gaze=[UnityEngine.Vector3]::new(0,0,1) },
            @{ n=$up; gaze=[UnityEngine.Vector3]::new(1,0.05,0).normalized },
            @{ n=$up; gaze=[UnityEngine.Vector3]::new(0,1,0) },
            @{ n=[UnityEngine.Vector3]::new(1,0,0); gaze=[UnityEngine.Vector3]::new(0.2,-0.5,0.8).normalized }
        )) {
            $launch=$zero
            Assert ([StupidTemplate.Patches.ContactStroke]::TryDirectBranchLaunch($true,$fixture.gaze,$fixture.n,6.8*$scale,[ref]$launch)) 'useful actual report/top/side contact starts a hit without a destination'
            Assert (($launch-$fixture.gaze.normalized*(6.8*$scale)).magnitude -lt 0.00001) 'direct yaw and pitch are exact, including level and shallow gaze with no automatic lift'
            $stroke=$zero
            $fullAt=0
            for ($frame=1; $frame -le 20; $frame++) {
                $previous=$stroke
                $stroke=[StupidTemplate.Patches.ContactStroke]::DirectBranchStrokeVelocity($launch,$stroke,1.25,($frame*$dt),$scale,$dt)
                Assert ($stroke.magnitude -gt 0) 'direct counter-motion begins on first contact frame, no settle timer'
                Assert (($stroke-$previous).magnitude -le 65*$scale*$dt+0.00002) 'direct prompt command preserves acceleration bound'
                Assert ([UnityEngine.Vector3]::Dot($stroke.normalized,$fixture.gaze.normalized) -gt 0.99999) 'every direct hand stroke retains exact gaze direction'
                $from=[UnityEngine.Vector3]::new(0,-0.25,0)*$scale
                $candidate=[StupidTemplate.Patches.ContactStroke]::BranchPushCandidate($from,$stroke,$fixture.n,$scale,$dt,0)
                $tangent=$from+[UnityEngine.Vector3]::ProjectOnPlane(($candidate-$from),$fixture.n)
                $target=[StupidTemplate.Patches.ContactStroke]::BranchPushTarget($from,$tangent,$fixture.n,$stroke,$dt)
                Assert (($from-$target-$stroke*$dt).magnitude -lt 0.00002) 'direct mesh projection preserves counter-motion in yaw and pitch'
                $target=[StupidTemplate.Patches.ContactStroke]::BranchContactTarget($from,$target,$fixture.n,$launch,0.03*$scale,$scale)
                $target=[StupidTemplate.Patches.ContactStroke]::ReachLimitedStroke($from,$target,$zero,1.47*$scale)
                $tol=[StupidTemplate.Patches.ContactStroke]::ContactCompression(0.03*$scale,$scale)
                Assert ([StupidTemplate.Patches.ContactStroke]::IsSafeContactTarget($from,$target,$fixture.n,$launch,$false,$tol)) 'delivered placement safety admits representative direct hit including report surface'
                if (!$fullAt -and ($stroke-$launch*1.04).magnitude -lt 0.0001) { $fullAt=$frame }
            }
            Assert ($fullAt*$dt -le 0.14) 'direct representative full command still reaches pace within 140ms'
            Assert (![StupidTemplate.Patches.ContactStroke]::TryDirectBranchLaunch($false,$fixture.gaze,$fixture.n,6.8*$scale,[ref]$launch)) 'no air swipe or force without actual contact'
        }
        $desired=$reportLook*(6.8*$scale)
        Assert (![StupidTemplate.Patches.ContactStroke]::DirectBranchReleaseReady($zero,$zero,$desired,1.25,0.2,$scale)) 'a timer-only stall never authorizes a direct launch release'
        Assert (![StupidTemplate.Patches.ContactStroke]::DirectBranchReleaseReady($desired/1.25,$desired,$desired,1.25,0.02,$scale)) 'one-frame incoming momentum cannot masquerade as a completed push'
        Assert (![StupidTemplate.Patches.ContactStroke]::DirectBranchReleaseReady($desired/1.25,$desired,$desired,1.25,0.05,$scale)) 'direct branch hit will not barely tap and release before completing the human swing'
        Assert ([StupidTemplate.Patches.ContactStroke]::DirectBranchReleaseReady($desired/1.25,$zero,$desired,1.25,0.09,$scale)) 'actual useful rig counter-motion can release without a catch plan after completing swing'
        Assert ([StupidTemplate.Patches.ContactStroke]::DirectBranchReleaseReady($zero,$desired,$desired,1.25,0.09,$scale)) 'native outgoing directed velocity can complete a direct hit after completing swing'
        Assert (![StupidTemplate.Patches.ContactStroke]::DirectBranchReleaseReady($desired*(-1),$desired*(-1),$desired,1.25,0.2,$scale)) 'backward actual motion cannot authorize release'
        $changed=[UnityEngine.Vector3]::new(1,0.2,0).normalized*(6.8*$scale)
        $turned=[StupidTemplate.Patches.ContactStroke]::DirectBranchStrokeVelocity($changed,$desired/1.25,1.25,0.1,$scale,$dt)
        Assert ([UnityEngine.Vector3]::Dot($turned.normalized,$changed.normalized) -gt 0.99999) 'head turn cannot retain an old-direction component while still on wood'
    }
    $launch=$zero
    Assert (![StupidTemplate.Patches.ContactStroke]::TryDirectBranchLaunch($true,$reportLook,($reportNormal*(-1)),6.8*$scale,[ref]$launch)) 'inward gaze refuses hit instead of silently projecting it sideways'
    Assert (![StupidTemplate.Patches.ContactStroke]::TryDirectBranchLaunch($true,$zero,$up,6.8*$scale,[ref]$launch)) 'missing gaze cannot authorize hit'
    Assert (![StupidTemplate.Patches.ContactStroke]::TryDirectBranchLaunch($true,$reportLook,$zero,6.8*$scale,[ref]$launch)) 'missing support normal cannot authorize hit'
}
# Explicitly authorized contact-triggered branch velocity assistance. This is
# not a relaxation for any legacy force site or for airborne steering.
$assistCalls = Calls $type 'TryApplyBranchContactAssist'
Assert ($assistCalls -match 'TryBranchAssistVelocity' -and $assistCalls -match 'IsBranchSurface' -and $assistCalls -match 'IsBranchAssistTracked' -and (Calls $type 'IsBranchAssistTracked') -match 'PropertyInfo::GetValue') 'assist independently validates compiled branch identity and native tracking'
Assert ($assistCalls -match 'BeginAssistedBranchRelease' -and $assistCalls -match 'BranchAssistLatch::Consume' -and $assistCalls -match 'Rigidbody::set_linearVelocity') 'one-shot assist prepares withdrawal and consumes latch before writing native velocity'
Assert ((Calls $type 'ObserveContactResult') -match 'TryApplyBranchContactAssist') 'post-solver observation owns assist after native jump calculation'
Assert ((Calls $type 'AutoBranch') -notmatch 'TryApplyBranchContactAssist') 'prefix never writes pre-solver assistance'
$assistOps = (($type.Methods | Where-Object Name -eq 'TryApplyBranchContactAssist').Body.Instructions | Where-Object Operand | ForEach-Object { $_.Operand.ToString() }) -join "`n"
foreach ($field in @('enableBranches','enableBranchAssist','rightControllerSecondaryButton','wallStrokeCollider','doubleWallLeft','wallManeuverSource','disableMovement')) {
    Assert ($assistOps -match "::$field") "assist validates live $field at point of effect"
}
Assert ($assistCalls -match 'get_IsWallTransitionActive' -and $assistCalls -match 'get_isKinematic' -and $assistCalls -match 'get_timeScale' -and $assistCalls -match 'GetHandReach') 'wall transitions, invalid body and out-of-reach native palms cannot authorize assist'
$trackingInit = (($type.Methods | Where-Object Name -eq '.cctor').Body.Instructions | Where-Object Operand | ForEach-Object { $_.Operand.ToString() }) -join "`n"
Assert ($trackingInit -match 'ConnectedControllerHandler' -and $trackingInit -match 'RightValid' -and $trackingInit -match 'LeftValid') 'internal native tracking adapter reads real validity properties rather than assuming valid'
Assert ((Calls $type 'BeginAssistedBranchRelease') -match 'ReleaseWallHand' -and (Calls $type 'BeginAssistedBranchRelease') -match 'ClearGroundTransition') 'assisted arms withdraw rather than remaining a second planted anchor'
$velocityWrites = @()
foreach ($method in $type.Methods) {
    if (!$method.HasBody) { continue }
    foreach ($ins in $method.Body.Instructions) {
        if ($ins.Operand -and $ins.OpCode.Name -match '^call' -and $ins.Operand.ToString() -match 'Rigidbody::(set_linearVelocity|set_velocity|AddForce|MovePosition)') { $velocityWrites += $method.Name }
    }
}
Assert ($velocityWrites.Count -eq 1 -and $velocityWrites[0] -eq 'TryApplyBranchContactAssist') 'delivered controller has exactly one body writer, only in audited contact method'
foreach ($name in @('ResetContactStrokes','ClearBranchCommitment','BeginHandCommandFrame')) {
    $ops = (($type.Methods | Where-Object Name -eq $name).Body.Instructions | Where-Object Operand | ForEach-Object { $_.Operand.ToString() }) -join "`n"
    Assert ($ops -notmatch '::branchAssistLatch') 'activation toggles and mode resets cannot rearm a still-planted assist'
}
foreach ($scale in @(0.5,1,2)) {
    foreach ($hz in @(72,90,120)) {
        $latch = [StupidTemplate.Patches.ContactStroke+BranchAssistLatch]::new()
        Assert ($latch.Armed) 'fresh scene/contact latch is initially armed'
        $latch.Consume(10)
        for ($i=1; $i -le $hz; $i++) {
            $latch.Observe($true,(10+$i/$hz))
            Assert (!$latch.Armed) 'continuous contact cannot repeat assist even long after cooldown'
        }
        $latch.Observe($false,11.01)
        Assert (!$latch.Armed) 'single solver contact flicker does not rearm'
        $latch.Observe($true,11.02)
        $latch.Observe($false,11.03)
        Assert (!$latch.Armed) 'an intervening touch resets contact-clear confirmation'
        $latch.Observe($false,11.04)
        Assert ($latch.Armed) 'two native-clear frames after cooldown rearm next actual collision'
        $latch.Consume(12)
        $latch.Observe($false,12.01); $latch.Observe($false,12.02)
        Assert (!$latch.Armed) 'clearing contact cannot bypass minimum inter-launch interval'
        $latch.Observe($false,12.20)
        Assert ($latch.Armed) 'sustained clear contact rearms after interval'
        foreach ($fixture in @(
            @{ gaze=$reportLook; n=$reportNormal },
            @{ gaze=$forward; n=$up },
            @{ gaze=$up; n=$up },
            @{ gaze=[UnityEngine.Vector3]::new(0.2,-0.6,0.8).normalized; n=[UnityEngine.Vector3]::new(1,0,0) }
        )) {
            foreach ($incoming in @($zero,($fixture.gaze*3*$scale),($fixture.gaze*(-4*$scale)),([UnityEngine.Vector3]::new(2,-3,1)*$scale))) {
                $out=$zero
                $ok=[StupidTemplate.Patches.ContactStroke]::TryBranchAssistVelocity($true,$true,$true,$true,$true,$true,$fixture.gaze,$fixture.n,$incoming,7,8*$scale,$scale,[ref]$out)
                Assert $ok 'real useful tracked branch contact authorizes a capped launch'
                Assert ([UnityEngine.Vector3]::Dot($out.normalized,$fixture.gaze.normalized) -gt 0.99999) 'ordinary incoming movement becomes exact gaze direction'
                Assert ($out.magnitude -ge 7*$scale - 0.00002 -and $out.magnitude -le 8*$scale + 0.00002) 'upward and level launches stay within slider-to-native speed bounds'
                Assert (($out-$incoming).magnitude -le 16*$scale+0.00002) 'launch correction stays capped at twice native limit'
            }
        }
        for ($gate=0; $gate -lt 6; $gate++) {
            $g=@($true,$true,$true,$true,$true,$true); $g[$gate]=$false
            $out=$zero
            Assert (![StupidTemplate.Patches.ContactStroke]::TryBranchAssistVelocity($g[0],$g[1],$g[2],$g[3],$g[4],$g[5],$reportLook,$reportNormal,$zero,7,8*$scale,$scale,[ref]$out)) 'each activation/enable/tracking/current-contact/wood/armed gate is mandatory'
        }
        foreach ($speed in @(2,6.8,14,100)) {
            $out=$zero
            Assert ([StupidTemplate.Patches.ContactStroke]::TryBranchAssistVelocity($true,$true,$true,$true,$true,$true,$forward,$up,$zero,$speed,8*$scale,$scale,[ref]$out)) 'valid speed setting launches at every refresh/player scale'
            Assert ($out.magnitude -le 8*$scale+0.00001 -and $out.magnitude -le 14*$scale+0.00001) 'slider cannot exceed native/absolute launch cap'
        }
        $out=$zero
        Assert (![StupidTemplate.Patches.ContactStroke]::TryBranchAssistVelocity($true,$true,$true,$true,$true,$true,$reportLook,($reportNormal*(-1)),$zero,7,8*$scale,$scale,[ref]$out)) 'force cannot launch through supporting wood or silently turn gaze sideways'
        Assert ([StupidTemplate.Patches.ContactStroke]::TryBranchAssistVelocity($true,$true,$true,$true,$true,$true,$forward,$up,($forward*(-100*$scale)),7,8*$scale,$scale,[ref]$out)) 'extreme incoming collision uses bounded correction'
        Assert (($out-$forward*(-100*$scale)).magnitude -le 16*$scale+0.00001) 'extreme incoming velocity never gets an unlimited snap correction'
        foreach ($bad in @([single]::NaN,[single]::PositiveInfinity,[single]::NegativeInfinity)) {
            Assert (![StupidTemplate.Patches.ContactStroke]::TryBranchAssistVelocity($true,$true,$true,$true,$true,$true,([UnityEngine.Vector3]::new($bad,0,1)),$up,$zero,7,8*$scale,$scale,[ref]$out)) 'invalid gaze cannot write a nonfinite body velocity'
            Assert (![StupidTemplate.Patches.ContactStroke]::TryBranchAssistVelocity($true,$true,$true,$true,$true,$true,$forward,$up,$zero,$bad,8*$scale,$scale,[ref]$out)) 'invalid slider cannot authorize assistance'
        }
        # Session 20261014T004639708Z: shallow incoming gaze on a branch facet
        # (about -0.20 normal dot) and under-branch contact launch along bark tangents.
        $glancingNormal = [UnityEngine.Vector3]::new(-0.0305,0.94,-0.3416).normalized
        $glancingGaze = [UnityEngine.Vector3]::new(0.088,0.140,0.986).normalized
        Assert ([Math]::Abs([UnityEngine.Vector3]::Dot($glancingGaze,$glancingNormal) + 0.20) -lt 0.02) 'glancing fixture represents shallow inward contact, not a through-surface gaze'

                $glancingDir = $zero
        Assert ([StupidTemplate.Patches.ContactStroke]::TryBranchLaunchDirection($glancingGaze,$glancingNormal,[ref]$glancingDir)) 'glancing bark side contact admits a gaze-aligned tangent launch'
        Assert ([Math]::Abs([UnityEngine.Vector3]::Dot($glancingDir,$glancingNormal)) -lt 0.0001) 'glancing launch is tangent to the bark surface'
        Assert ([UnityEngine.Vector3]::Dot($glancingDir,$glancingGaze) -gt 0.85) 'glancing launch preserves gaze heading'
        Assert ([StupidTemplate.Patches.ContactStroke]::TryBranchAssistVelocity($true,$true,$true,$true,$true,$true,$glancingGaze,$glancingNormal,$zero,6.8,8*$scale,$scale,[ref]$out)) 'branch assist fires on glancing bark contact'
        $underNormal = [UnityEngine.Vector3]::new(0,-0.92,-0.39).normalized
        $underGaze = [UnityEngine.Vector3]::new(0,0.28,0.96).normalized
        $underDir = $zero
        Assert ([StupidTemplate.Patches.ContactStroke]::TryBranchLaunchDirection($underGaze,$underNormal,[ref]$underDir)) 'under-branch forward/up gaze admits a tangent launch'
        Assert ([UnityEngine.Vector3]::Dot($underDir,$underGaze) -gt 0.25 -and [StupidTemplate.Patches.ContactStroke]::IsGazeAligned($underDir,$underGaze)) 'under-branch launch stays aligned with gaze heading'
        Assert ([StupidTemplate.Patches.ContactStroke]::TryBranchAssistVelocity($true,$true,$true,$true,$true,$true,$underGaze,$underNormal,$zero,6.8,8*$scale,$scale,[ref]$out)) 'branch assist fires under overhead branch'
        # Session 20261014T225749766Z: tree trunk scaling gaze, facing-wall tangent safety, and low-bounce human ground scoop.
        $trunkNormal = [UnityEngine.Vector3]::new(0.992,0.003,-0.129).normalized
        $trunkScaleGaze = [UnityEngine.Vector3]::new(-0.755,0.644,0.125).normalized
        Assert ([StupidTemplate.Patches.ContactStroke]::WantsTreeTrunkScaling($trunkScaleGaze,$trunkNormal)) 'looking up and into a tree trunk selects active trunk scaling'
        Assert (![StupidTemplate.Patches.ContactStroke]::WantsTreeTrunkScaling([UnityEngine.Vector3]::new(0,0.2,-1).normalized,$trunkNormal)) 'shallow or away gaze on a trunk still selects branch hit-off'
        $facingWallGaze = [UnityEngine.Vector3]::new(-0.98,0.15,0.12).normalized
        $wallClimbDir = [StupidTemplate.Patches.ContactStroke]::ScalingDirection($facingWallGaze,$trunkNormal)
        $wallCand = [StupidTemplate.Patches.ContactStroke]::WallPushIntoCandidate($zero,$trunkNormal,$wallClimbDir,7,$scale,$dt,0)
        $wallTarg = [StupidTemplate.Patches.ContactStroke]::WallPushTarget($zero,$wallCand,$trunkNormal,0.03*$scale,$scale)
        $wallTol = [StupidTemplate.Patches.ContactStroke]::ContactCompression(0.03*$scale,$scale)
        Assert ([StupidTemplate.Patches.ContactStroke]::IsSafeContactTarget($zero,$wallTarg,$trunkNormal,$facingWallGaze,$true,$wallTol)) 'facing-wall upward stroke passes wall safety guard without reverse/outward refusal'
        Assert ([UnityEngine.Vector3]::Dot(($zero-$wallTarg),$trunkNormal) -le $wallTol+0.00001) 'facing-wall stroke never pushes the player away from the wall'
        foreach ($front in @($true,$false)) {
            $humanSample = [StupidTemplate.Patches.ContactStroke]::SampleHumanGroundRun(0.25,0.6,0.18,$front)
            $humanRelease = [StupidTemplate.Patches.ContactStroke]::SampleHumanGroundRun(0.75,0.6,0.18,$front)
            Assert ($humanSample.y -lt 0 -and $humanRelease.y -le 0.0901) 'human ground run stays low to the ground during both scoop and recovery'
            $scoopPush = [StupidTemplate.Patches.ContactStroke]::HumanGroundPushTarget($zero,$forward,[UnityEngine.Vector3]::new(1,0,0),$up,0.25,$front,$front,8.5,$scale,$dt)
            Assert (($zero-$scoopPush).z -gt 0 -and [StupidTemplate.Patches.ContactStroke]::IsSafeContactTarget($zero,$scoopPush,$up,$forward,$false)) 'human ground scoop and back-hand push propel forward safely without upward bounce'
        }
        # Distance-boosted branch speed & ballistic arc solve for distant branches.
        $closeBoost = [StupidTemplate.Patches.ContactStroke]::DistanceBoostedBranchSpeed(6.8, 1.2*$scale, 0.0, 9.5*$scale, $scale)
        $farBoost = [StupidTemplate.Patches.ContactStroke]::DistanceBoostedBranchSpeed(6.8, 4.8*$scale, 0.35, 9.5*$scale, $scale)
        Assert ($farBoost -gt $closeBoost -and $farBoost -ge 9.0*$scale -and $farBoost -le 9.5*$scale + 0.0001) 'distant branch target boosts launch speed toward native cap'
        # Consistent hit power: the same branch must hit the same regardless of gaze pitch, and only
        # distance may raise it. This is the "sometimes hard, sometimes soft" feedback in code form.
        $nearLevel = [StupidTemplate.Patches.ContactStroke]::BranchHitSpeed(6.8, 1.4*$scale, 9.5*$scale, $scale)
        $nearLookUp = [StupidTemplate.Patches.ContactStroke]::DistanceBoostedBranchSpeed(6.8, 1.4*$scale, 0.9, 9.5*$scale, $scale)
        $nearLookDown = [StupidTemplate.Patches.ContactStroke]::DistanceBoostedBranchSpeed(6.8, 1.4*$scale, -0.9, 9.5*$scale, $scale)
        Assert ([Math]::Abs($nearLevel-$nearLookUp) -lt 0.0001 -and [Math]::Abs($nearLevel-$nearLookDown) -lt 0.0001) 'branch hit power is identical at any gaze pitch'
        $nearPower = [StupidTemplate.Patches.ContactStroke]::BranchHitSpeed(6.8, 1.0*$scale, 9.5*$scale, $scale)
        $midPower = [StupidTemplate.Patches.ContactStroke]::BranchHitSpeed(6.8, 2.8*$scale, 9.5*$scale, $scale)
        $farPower = [StupidTemplate.Patches.ContactStroke]::BranchHitSpeed(6.8, 4.9*$scale, 9.5*$scale, $scale)
        Assert ($nearPower -ge 8.5*$scale -and $midPower -gt $nearPower -and $farPower -gt $midPower -and $farPower -le 9.5*$scale + 0.0001) 'every branch hit lands above baseline power and farther branches hit harder'
        # Native gravity does not scale with the monkey, so a distant-branch fixture
        # must sit inside what the native speed cap of this scale can actually reach.
        $ballisticCap = 9.5*$scale
        $farPalm = [UnityEngine.Vector3]::new(0, 0.30*$scale, [single](0.4*$ballisticCap*$ballisticCap/9.81))
        $ballisticOut = $zero
        [single]$ballisticTime = 0
        $solvedBallistic = [StupidTemplate.Patches.ContactStroke]::TryBallisticBranchLaunch($zero, $farPalm, $up, 0.95*$scale, 0.03*$scale, $gravity, $ballisticCap, $up, [UnityEngine.Vector3]::new(0,0.28,0.96).normalized, [ref]$ballisticOut, [ref]$ballisticTime)
        Assert ($solvedBallistic -and $ballisticTime -gt 0.15 -and $ballisticOut.magnitude -le $ballisticCap + 0.0001) 'ballistic branch launch solver finds a gravity-compensated arc to a distant branch'
        $beyondPalm = [UnityEngine.Vector3]::new(0, 0.30*$scale, [single](1.1*$ballisticCap*$ballisticCap/9.81))
        $beyondOut = $zero
        [single]$beyondTime = 0
        Assert (![StupidTemplate.Patches.ContactStroke]::TryBallisticBranchLaunch($zero, $beyondPalm, $up, 0.95*$scale, 0.03*$scale, $gravity, $ballisticCap, $up, [UnityEngine.Vector3]::new(0,0.28,0.96).normalized, [ref]$beyondOut, [ref]$beyondTime)) 'branch beyond the native speed budget is refused instead of over-specced'
        # Red wall identification ("pit upper slippery wall") and slip-slap upward rebound direction.
        Assert ([StupidTemplate.Patches.ContactStroke]::IsRedWallName('pit upper slippery wall')) 'forest upper slippery red wall name is recognized'
        Assert (![StupidTemplate.Patches.ContactStroke]::IsRedWallName('pit lower slippery wall')) 'lower ordinary slippery wall is not misclassified as red wall'
        $redNormal = [UnityEngine.Vector3]::new(-0.836, -0.354, 0.419).normalized
        $slipDir = [StupidTemplate.Patches.ContactStroke]::RedWallSlipSlapDirection($forward, $redNormal)
        Assert ($slipDir.y -gt 0.50 -and [Math]::Abs([UnityEngine.Vector3]::Dot($slipDir, $redNormal)) -lt 0.0001) 'red-wall slip-slap direction drives strongly upward and forward along the wall plane'
        # Structural canopy identification (supports, bridges, platforms, beams, ramps).
        foreach ($structName in @('supports','SmallPlatform','bridge_plank','RoofWood','TreeHouseRamp','beam_01')) {
            Assert ([StupidTemplate.Patches.ContactStroke]::IsStructuralCanopyName($structName)) "structural canopy surface $structName is recognized for branching/hit-off"
        }
        Assert (![StupidTemplate.Patches.ContactStroke]::IsStructuralCanopyName('SmallTrees')) 'natural tree trunk is not marked as structural canopy'
        # Unified double-wall motion: all styles resolve to one consistent downward-pushing circular climb.
        $elevStyle = [StupidTemplate.Patches.ContactStroke+DoubleWallStyle]::Elevator
        $spiderStyle = [StupidTemplate.Patches.ContactStroke+DoubleWallStyle]::Spider
        $tuxStyle = [StupidTemplate.Patches.ContactStroke+DoubleWallStyle]::Tux
        $adaptStyle = [StupidTemplate.Patches.ContactStroke+DoubleWallStyle]::Adaptive
        Assert ([StupidTemplate.Patches.ContactStroke]::SelectDoubleWallStyle($adaptStyle, 0.4*$scale, 0.9*$scale, $scale) -eq $elevStyle) 'double wall always selects unified circular downward-pushing climb'
        Assert ([StupidTemplate.Patches.ContactStroke]::SelectDoubleWallStyle($spiderStyle, 2.0*$scale, 1.3*$scale, $scale) -eq $elevStyle) 'all other double-wall styles are unified into one circular downward-pushing climb'
        Assert ([StupidTemplate.Patches.ContactStroke]::SelectDoubleWallStyle($tuxStyle, 3.8*$scale, 0.9*$scale, $scale) -eq $elevStyle) 'high momentum also uses unified circular downward-pushing climb'
        foreach ($dwStyle in @($elevStyle, $spiderStyle, $tuxStyle)) {
            $dwDirR = [StupidTemplate.Patches.ContactStroke]::DoubleWallStrokeDirection($dwStyle, 0.2, $true, $forward, [UnityEngine.Vector3]::new(-1,0,0), 8.5)
            $dwDirL = [StupidTemplate.Patches.ContactStroke]::DoubleWallStrokeDirection($dwStyle, 0.7, $false, $forward, [UnityEngine.Vector3]::new(1,0,0), 8.5)
            Assert ($dwDirR.y -gt 0.75 -and $dwDirL.y -gt 0.75) "double-wall style $dwStyle maintains strong upward climb vector"
        }
        # Front-scoop stomach-to-front right arm (reaches down to touch ground) & close back-hand drive kinematics.
        $frontStart = [StupidTemplate.Patches.ContactStroke]::HumanGroundArmPose(0.0, 0.6, $true, $true, $scale)
        $frontEnd = [StupidTemplate.Patches.ContactStroke]::HumanGroundArmPose(0.54, 0.6, $true, $true, $scale)
        $backStart = [StupidTemplate.Patches.ContactStroke]::HumanGroundArmPose(0.0, 0.6, $false, $false, $scale)
        $backEnd = [StupidTemplate.Patches.ContactStroke]::HumanGroundArmPose(0.54, 0.6, $false, $false, $scale)
        Assert ($frontStart.z -gt 0.20*$scale -and $frontEnd.z -lt 0.10*$scale -and $frontEnd.z -ge 0 -and $frontEnd.x -le 0.05*$scale -and $frontEnd.y -le -0.50*$scale) 'dominant front arm keeps a compact low scoop in front of the head and pulls back into the stomach'
        Assert ($backStart.z -lt 0.10*$scale -and $backEnd.z -lt -0.18*$scale -and $backEnd.y -lt $backStart.y -and $backEnd.y -le -0.54*$scale) 'back hand stays tucked beside the hip, pushes back and down, and never swings far behind the back'
        $backRelease = [StupidTemplate.Patches.ContactStroke]::HumanGroundArmPose(0.67, 0.6, $false, $false, $scale)
        Assert ($backRelease.z -gt $backEnd.z) 'ground secondary arm begins returning forward immediately during release so it never stays behind'
        Assert (![StupidTemplate.Patches.ContactStroke]::CanRunOnGround($true, 3.20*$scale, 0.0, $false, $true, $false, $scale)) 'ground running is strictly disabled when the only floor is far below the player'
        Assert ([StupidTemplate.Patches.ContactStroke]::CanRunOnGround($true, 1.42*$scale, 0.0, $false, $true, $false, $scale)) 'standing height ground runs without a real palm on the floor'
        Assert (![StupidTemplate.Patches.ContactStroke]::CanRunOnGround($true, 0.60*$scale, 1.35*$scale, $false, $true, $false, $scale)) 'ground running is strictly disabled while rising or falling in the air'
        # Unknowns DC Branch Mod: hit off branch -> hit threshold -> extend out -> freeze -> smooth return -> re-DC for both controllerTransforms.
        Assert ([StupidTemplate.Patches.ContactStroke]::IsHandInDcRearCone([UnityEngine.Vector3]::new(0,-0.2,-0.5)*$scale, $zero, $forward, 100)) 'hand behind head within rear angle cone is detected for DC Branch'
        Assert (![StupidTemplate.Patches.ContactStroke]::IsHandInDcRearCone([UnityEngine.Vector3]::new(0,0,0.6)*$scale, $zero, $forward, 100)) 'hand in front of head is outside DC Branch rear cone'
        $dcTarget = $zero
        $dcOk = [StupidTemplate.Patches.ContactStroke]::TryComputeDcBranchDriftTarget([UnityEngine.Vector3]::new(0,-0.2,-0.45)*$scale, $zero, $zero, [UnityEngine.Vector3]::new(0,-2,-18)*$scale, [UnityEngine.Vector3]::new(0,-50,-2200)*$scale, 14, $true, 1200, 1.6, 0.95*$scale, $scale, [ref]$dcTarget)
        Assert ($dcOk -and $dcTarget.z -lt -0.5*$scale -and $dcTarget.magnitude -le 0.95*$scale) 'DC Branch drift target locks rear hand outward within legal arm reach'
        $dcPhase = [StupidTemplate.Patches.ContactStroke+DcBranchPhase]::Idle
        $dcStart = [UnityEngine.Vector3]::new(0.2,-0.2,-0.35)*$scale
        $dcExtended = [UnityEngine.Vector3]::new(0.22,-0.22,-0.80)*$scale
        $dcNat = [UnityEngine.Vector3]::new(0.2,-0.2,0.15)*$scale
        $extPose = [StupidTemplate.Patches.ContactStroke]::EvaluateDcBranchCyclePose(0.04, 0.08, 0.20, 0.14, $dcStart, $dcExtended, $dcNat, $zero, 0.95*$scale, [ref]$dcPhase)
        Assert ($dcPhase -eq [StupidTemplate.Patches.ContactStroke+DcBranchPhase]::Extending -and $extPose.z -lt $dcStart.z) 'DC Branch extends out smoothly after hitting threshold'
        $frzPose = [StupidTemplate.Patches.ContactStroke]::EvaluateDcBranchCyclePose(0.15, 0.08, 0.20, 0.14, $dcStart, $dcExtended, $dcNat, $zero, 0.95*$scale, [ref]$dcPhase)
        Assert ($dcPhase -eq [StupidTemplate.Patches.ContactStroke+DcBranchPhase]::Frozen -and ($frzPose - $dcExtended).magnitude -lt 0.001*$scale) 'DC Branch freezes at the extended pose during freeze window'
        $retPose = [StupidTemplate.Patches.ContactStroke]::EvaluateDcBranchCyclePose(0.35, 0.08, 0.20, 0.14, $dcStart, $dcExtended, $dcNat, $zero, 0.95*$scale, [ref]$dcPhase)
        Assert ($dcPhase -eq [StupidTemplate.Patches.ContactStroke+DcBranchPhase]::Returning -and $retPose.z -gt $frzPose.z -and $retPose.z -lt $dcNat.z) 'DC Branch smoothly returns toward natural pose after freeze'
        $donePose = [StupidTemplate.Patches.ContactStroke]::EvaluateDcBranchCyclePose(0.50, 0.08, 0.20, 0.14, $dcStart, $dcExtended, $dcNat, $zero, 0.95*$scale, [ref]$dcPhase)
        Assert ($dcPhase -eq [StupidTemplate.Patches.ContactStroke+DcBranchPhase]::Idle -and ($donePose - $dcNat).magnitude -lt 0.001*$scale) 'DC Branch completes cycle and resets to Idle so it can DC again'
        $smoothedCtrl = [StupidTemplate.Patches.ContactStroke]::SmoothHumanControllerPosition($dcExtended, $dcNat, $zero, 0.95*$scale, 18, $dt)
        Assert (($smoothedCtrl - $dcExtended).magnitude -gt 0 -and ($smoothedCtrl - $dcExtended).magnitude -lt ($dcNat - $dcExtended).magnitude) 'human controller anti-jitter filter smoothly damps position transitions'
        # ── Flash-Hogan minimum-jerk trajectory, muscle spring, tremor, wrist biomechanics ──
        Assert ([StupidTemplate.Patches.ContactStroke]::MinimumJerk(0) -eq 0 -and [Math]::Abs([StupidTemplate.Patches.ContactStroke]::MinimumJerk(1) - 1) -lt 0.00001) 'minimum-jerk trajectory starts and finishes exactly at rest'
        Assert ([Math]::Abs([StupidTemplate.Patches.ContactStroke]::MinimumJerk(0.5) - 0.5) -lt 0.00001) 'minimum-jerk mid-trajectory passes through the midpoint symmetrically'
        Assert ([StupidTemplate.Patches.ContactStroke]::MinimumJerk(0.1) -lt [StupidTemplate.Patches.ContactStroke]::MinimumJerk(0.5) -and [StupidTemplate.Patches.ContactStroke]::MinimumJerk(0.1) -lt 0.1) 'minimum-jerk eases out of rest instead of moving at constant velocity'
        $mjPrev = [StupidTemplate.Patches.ContactStroke]::MinimumJerk(0)
        $mjMonotonic = $true
        for ($m = 1; $m -le 40; $m++) {
            $mjNow = [StupidTemplate.Patches.ContactStroke]::MinimumJerk($m / 40.0)
            if ($mjNow -lt $mjPrev - 0.000001) { $mjMonotonic = $false }
            $mjPrev = $mjNow
        }
        Assert $mjMonotonic 'minimum-jerk trajectory never reverses direction'
        Assert ([Math]::Abs([StupidTemplate.Patches.ContactStroke]::Ease(0.37) - [StupidTemplate.Patches.ContactStroke]::MinimumJerk(0.37)) -lt 0.00001) 'all stroke easing now routes through minimum-jerk'
        $springVel = $zero
        $springStart = [UnityEngine.Vector3]::new(0.2, -0.2, -0.3) * $scale
        $springGoal = [UnityEngine.Vector3]::new(0.2, -0.2, 0.4) * $scale
        [double]$springGap = ($springStart - $springGoal).magnitude
        [double]$springMaxGap = 0.0
        $springPos = $springStart
        for ($f = 0; $f -lt 72; $f++) {
            $springPos = [StupidTemplate.Patches.ContactStroke]::StepHumanMuscleSpring($springPos, [ref]$springVel, $springGoal, $zero, 0.95*$scale, 20, $dt)
            [double]$gap = ($springPos - $springGoal).magnitude
            if ($gap -gt $springMaxGap) { $springMaxGap = $gap }
        }
        Assert ($springMaxGap -le $springGap * 1.02) 'critically damped muscle spring never overshoots the commanded limb pose'
        Assert (($springPos - $springGoal).magnitude -lt $springGap * 0.25) 'muscle spring settles onto the commanded pose without lingering error'
        Assert (![single]::IsNaN($springVel.x) -and ![single]::IsInfinity($springVel.x)) 'muscle spring velocity stays finite with no solver blow-up'
        $reachVel = $zero
        $reachPos = [StupidTemplate.Patches.ContactStroke]::StepHumanMuscleSpring($zero, [ref]$reachVel, [UnityEngine.Vector3]::new(0, 0, 3.0) * $scale, $zero, 0.95*$scale, 30, $dt)
        Assert ($reachPos.magnitude -le 0.9501 * $scale) 'muscle spring result is clamped to the legal arm envelope'
        $tremorA = [StupidTemplate.Patches.ContactStroke]::HumanPhysiologicalTremorOffset(1.0, $true, 1.0, $scale)
        $tremorB = [StupidTemplate.Patches.ContactStroke]::HumanPhysiologicalTremorOffset(1.4, $true, 1.0, $scale)
        $tremorLeft = [StupidTemplate.Patches.ContactStroke]::HumanPhysiologicalTremorOffset(1.0, $false, 1.0, $scale)
        Assert ($tremorA.magnitude -gt 0 -and $tremorA.magnitude -lt 0.006 * $scale) 'physiological tremor is present but stays under a centimetre'
        Assert (($tremorA - $tremorB).magnitude -gt 0.0001 * $scale) 'physiological tremor varies over time instead of freezing at a static offset'
        Assert (($tremorA - $tremorLeft).magnitude -gt 0.0001 * $scale) 'left and right hands tremble out of phase like separate motor units'
        Assert ([StupidTemplate.Patches.ContactStroke]::HumanPhysiologicalTremorOffset(1.0, $true, 0.0, $scale).magnitude -eq 0) 'zero tremor intensity fully disables the variance'
        $cadenceA = [StupidTemplate.Patches.ContactStroke]::HumanCadenceModulation(3.0, 1.0, 1.0)
        $cadenceB = [StupidTemplate.Patches.ContactStroke]::HumanCadenceModulation(3.0, 4.2, 1.0)
        Assert ($cadenceA -ne $cadenceB -and [Math]::Abs($cadenceA - 3.0) -lt 0.12 -and [Math]::Abs($cadenceB - 3.0) -lt 0.12) 'stride cadence drifts inside a natural few-percent band'
        $midReach = [UnityEngine.Vector3]::new(0.16, -0.34, 0.22) * $scale
        $leftMidReach = [UnityEngine.Vector3]::new(-0.16, -0.34, 0.22) * $scale
        $armRight = [UnityEngine.Vector3]::new(1, 0, 0)
        $arcRight = [StupidTemplate.Patches.ContactStroke]::ApplyShoulderElbowArc($midReach, $zero, $forward, $armRight, $true, 0.95*$scale, $scale)
        $arcLeft = [StupidTemplate.Patches.ContactStroke]::ApplyShoulderElbowArc($leftMidReach, $zero, $forward, $armRight, $false, 0.95*$scale, $scale)
        Assert ($arcRight.x -gt $midReach.x -and $arcLeft.x -lt $leftMidReach.x) 'shoulder-to-elbow arc bows each arm outward on its own side'
        $arcCrossed = [StupidTemplate.Patches.ContactStroke]::ApplyShoulderElbowArc($midReach, $zero, $forward, $armRight, $false, 0.95*$scale, $scale)
        Assert (($arcCrossed - $midReach).magnitude -lt 0.00001 * $scale) 'a palm already across the midline is never bowed further across'
        Assert ($arcRight.magnitude -le 0.9501 * $scale -and $arcLeft.magnitude -le 0.9501 * $scale) 'shoulder arc stays inside the legal arm reach'
        $rollPushStart = [StupidTemplate.Patches.ContactStroke]::HumanWristRollDegrees(0.0, $true, $true)
        $rollPushEnd = [StupidTemplate.Patches.ContactStroke]::HumanWristRollDegrees(0.55, $true, $true)
        $rollWhip = [StupidTemplate.Patches.ContactStroke]::HumanWristRollDegrees(0.74, $true, $false)
        $rollLeft = [StupidTemplate.Patches.ContactStroke]::HumanWristRollDegrees(0.74, $false, $false)
        Assert ($rollPushStart -gt 0 -and $rollPushEnd -lt 0 -and $rollPushStart -gt $rollPushEnd) 'wrist pronates flat into the strike and rolls through the push'
        Assert ([Math]::Abs($rollWhip) -gt 8 -and [Math]::Abs($rollWhip) -gt [Math]::Abs($rollPushEnd)) 'released wrist whips into a real follow-through roll'
        Assert ($rollWhip * $rollLeft -lt 0) 'left and right wrists roll in opposite directions like mirrored forearms'
        $pitchPush = [StupidTemplate.Patches.ContactStroke]::HumanWristPitchDegrees(0.55, $true)
        $pitchRecover = [StupidTemplate.Patches.ContactStroke]::HumanWristPitchDegrees(0.62, $false)
        Assert ($pitchPush -gt 10 -and $pitchPush -lt 16) 'contacting wrist presses forward into the surface'
        Assert ($pitchRecover -gt $pitchPush) 'wrist extends past the contact angle as it leaves the surface (follow-through)'
        Assert ([Math]::Abs([StupidTemplate.Patches.ContactStroke]::HumanWristPitchDegrees(0.99, $false) + 8) -lt 0.01) 'wrist resets to neutral extension before the next stroke'
        # Lobby tracking, hit detection, chase detection, multi-tagger cut-off prediction, chill spot & one-arm tag flick.
        $predPos = [StupidTemplate.Patches.ContactStroke]::PredictPlayerFuturePosition([UnityEngine.Vector3]::new(0,2,0)*$scale, [UnityEngine.Vector3]::new(0,0,5)*$scale, [UnityEngine.Vector3]::new(0,0,2)*$scale, 0.4)
        Assert ($predPos.z -gt 2.0*$scale) 'player trajectory predictor projects velocity and acceleration forward'
        Assert ([StupidTemplate.Patches.ContactStroke]::IsPlayerHandHitting([UnityEngine.Vector3]::new(0,-4,-3)*$scale, [UnityEngine.Vector3]::new(0,0,4)*$scale, $scale)) 'player hand hit detector identifies downward/backward surface push strokes'
        Assert (![StupidTemplate.Patches.ContactStroke]::IsPlayerHandHitting([UnityEngine.Vector3]::new(0,0,4)*$scale, [UnityEngine.Vector3]::new(0,0,4)*$scale, $scale)) 'idle hand moving with body is not misclassified as a surface hit'
        Assert ([StupidTemplate.Patches.ContactStroke]::IsBeingChased($zero, $forward*(3*$scale), [UnityEngine.Vector3]::new(0,0,-6)*$scale, $forward*(6.5*$scale), $forward, $scale)) 'chaser closing distance behind survivor is detected as actively chasing'
        Assert (![StupidTemplate.Patches.ContactStroke]::IsBeingChased($zero, $zero, [UnityEngine.Vector3]::new(0,0,25)*$scale, $forward*(5*$scale), $forward, $scale)) 'distant player moving away is not flagged as chasing'
        $escapeVec = $zero
        $pinched = [StupidTemplate.Patches.ContactStroke]::TryDetectCutOffPinch($zero, $forward*(5*$scale), [UnityEngine.Vector3]::new(0,0,-4)*$scale, $forward*(6*$scale), [UnityEngine.Vector3]::new(3,0,5)*$scale, [UnityEngine.Vector3]::new(-4,0,-2)*$scale, $scale, [ref]$escapeVec)
        Assert ($pinched -and $escapeVec.y -gt 0.15 -and $escapeVec.x -lt 0) 'multi-tagger cut-off detector identifies trailing + intercepting pinch and computes lateral/upward escape route'
        $highPerchScore = [StupidTemplate.Patches.ContactStroke]::ChillSpotScore($zero, [UnityEngine.Vector3]::new(0,4.5,3)*$scale, [UnityEngine.Vector3]::new(0,0,-10)*$scale, $scale)
        $lowDangerScore = [StupidTemplate.Patches.ContactStroke]::ChillSpotScore($zero, [UnityEngine.Vector3]::new(0,-1,-4)*$scale, [UnityEngine.Vector3]::new(0,0,-6)*$scale, $scale)
        Assert ($highPerchScore -gt $lowDangerScore) 'chill spot scorer prefers elevated canopy branch away from taggers'
        [bool]$flickRight = $false
        $flickPos = $zero
        $flickAim = $zero
        $canFlick = [StupidTemplate.Patches.ContactStroke]::TryComputeTagFlick($zero, [UnityEngine.Vector3]::new(1,0,0), [UnityEngine.Vector3]::new(0.4,0,0.8)*$scale, $zero, 0.95*$scale, 0.95*$scale, 0.5, $scale, [ref]$flickRight, [ref]$flickPos, [ref]$flickAim)
        Assert ($canFlick -and $flickRight -and $flickPos.magnitude -le 0.9501*$scale -and $flickPos.z -gt 0.4*$scale -and $flickAim.z -gt 0.7) 'one-arm tag flick reaches out toward prey within legal arm envelope'
        # Rear/underbranch hold release, quick front return, bounded step speed & Double Wall Offsets recognition.
        Assert ([StupidTemplate.Patches.ContactStroke]::ShouldReleaseRearOrUnderBranchHold($zero, $forward, [UnityEngine.Vector3]::new(0,-0.2,-0.32)*$scale, [UnityEngine.Vector3]::new(0,1,0), 0.05, $scale)) 'deeply rear-pinned arm behind the torso is immediately flagged for release'
        Assert ([StupidTemplate.Patches.ContactStroke]::ShouldReleaseRearOrUnderBranchHold($zero, $forward, [UnityEngine.Vector3]::new(0,-0.2,-0.15)*$scale, [UnityEngine.Vector3]::new(0,1,0), 0.16, $scale)) 'slightly behind-the-back branch hold releases after quick 0.14s budget'
        Assert ([StupidTemplate.Patches.ContactStroke]::ShouldReleaseRearOrUnderBranchHold($zero, $forward, [UnityEngine.Vector3]::new(0,0.3,0.1)*$scale, [UnityEngine.Vector3]::new(0,-1,0), 0.25, $scale)) 'under-branch hold releases quickly instead of lingering behind/underneath'
        $frontReturn = [StupidTemplate.Patches.ContactStroke]::QuickRearHandReturnTarget([UnityEngine.Vector3]::new(0.2,-0.2,-0.35)*$scale, [UnityEngine.Vector3]::new(0.2,-0.2,-0.25)*$scale, $zero, $forward, [UnityEngine.Vector3]::new(1,0,0), $true, 0.95*$scale, $scale)
        Assert ($frontReturn.z -gt 0.10*$scale) 'rear hand return target brings the arm back in front of the torso when controller is behind the back'
        $boundedStep = [StupidTemplate.Patches.ContactStroke]::BoundHumanBranchStep($zero, [UnityEngine.Vector3]::new(0,0,-1.5)*$scale, 8.8, $scale, $dt)
        Assert ($boundedStep.magnitude -le (11.5 * $scale * $dt + 0.0001 * $scale)) 'single-frame branch push step is bounded to human hand speed so the arm never teleports invisibly on one hit'
        $dwIdxA = -1; $dwIdxB = -1; $dwPtA = $zero; $dwNormA = $zero; $dwPtB = $zero; $dwNormB = $zero
        $dwMatched = [StupidTemplate.Patches.ContactStroke]::TryMatchDoubleWallOffsets(
            [UnityEngine.Vector3]::new(-72.6, 6.5, -54.8),
            [StupidTemplate.Patches.HarmonyPatches]::DoubleWallOffsets,
            [StupidTemplate.Patches.HarmonyPatches]::DoubleWallOffsetNormals,
            4.6, 1.0, [ref]$dwIdxA, [ref]$dwIdxB, [ref]$dwPtA, [ref]$dwNormA, [ref]$dwPtB, [ref]$dwNormB)
        Assert ($dwMatched -and $dwIdxA -ge 0 -and $dwIdxB -ge 0 -and [UnityEngine.Vector3]::Dot($dwNormA, $dwNormB) -lt -0.5) 'Double Wall Offsets immediately recognize the Forest double-wall corridor pair'
        # ── New assertions for ground mid-air prevention, front hand envelope, Lucio wall run, 75-deg upward double-wall & directional DC branch ──
        Assert (![StupidTemplate.Patches.ContactStroke]::CanRunOnGround($true, 1.45*$scale, -3.5*$scale, $false, $true, $true, $scale)) 'ground running is blocked when airborne high above ground or falling between branches'
        Assert ([StupidTemplate.Patches.ContactStroke]::CanRunOnGround($true, 0.62*$scale, 0.1*$scale, $false, $true, $false, $scale)) 'ground running is allowed when settled near the ground'
        $clampedGroundFront = [StupidTemplate.Patches.ContactStroke]::ClampHumanGroundHandEnvelope([UnityEngine.Vector3]::new(0.1,-0.65,-0.25)*$scale, $zero, $forward, [UnityEngine.Vector3]::new(1,0,0), $true, $true, 0.95*$scale, $scale)
        Assert ($clampedGroundFront.z -ge 0.059*$scale -and $clampedGroundFront.y -ge -0.681*$scale -and $clampedGroundFront.y -le -0.55*$scale -and $clampedGroundFront.magnitude -le 0.95*0.861*$scale) 'ground front hand stays strictly in front of rig and reaches down to touch the ground surface'
        $lucioRightWallSide = [StupidTemplate.Patches.ContactStroke]::LucioWallHandDirection($true, $true, $forward, [UnityEngine.Vector3]::new(-1,0,0))
        $lucioLeftOuter = [StupidTemplate.Patches.ContactStroke]::LucioWallHandDirection($false, $true, $forward, [UnityEngine.Vector3]::new(-1,0,0))
        Assert ($lucioRightWallSide.y -gt $lucioLeftOuter.y -and $lucioLeftOuter.z -gt $lucioRightWallSide.z -and $lucioRightWallSide.y -gt 0.7) 'Lucio wall run: wall-side arm drives strongly upward (downward push) while outer arm pulls forward and down for speed'
        $wallSideClamped = [StupidTemplate.Patches.ContactStroke]::ClampHumanWallHandEnvelope([UnityEngine.Vector3]::new(0.6,-0.2,-0.35)*$scale, $zero, $forward, [UnityEngine.Vector3]::new(-1,0,0), $true, 0.95*$scale, $scale)
        $wallOuterClamped = [StupidTemplate.Patches.ContactStroke]::ClampHumanWallHandEnvelope([UnityEngine.Vector3]::new(0.6,-0.2,-0.35)*$scale, $zero, $forward, [UnityEngine.Vector3]::new(-1,0,0), $false, 0.95*$scale, $scale)
        Assert ($wallSideClamped.z -ge -0.061*$scale -and $wallOuterClamped.z -ge 0.029*$scale -and $wallSideClamped.y -le -0.119*$scale -and $wallSideClamped.magnitude -le 0.95*0.89*$scale) 'wall hand envelope keeps arms at stomach/rib height while reaching the wall surface'
        $backGroundStart = [StupidTemplate.Patches.ContactStroke]::HumanGroundArmPose(0.05, 0.5, $false, $false, $scale)
        $backGroundEnd = [StupidTemplate.Patches.ContactStroke]::HumanGroundArmPose(0.50, 0.5, $false, $false, $scale)
        Assert ($backGroundEnd.z -lt $backGroundStart.z -and $backGroundEnd.z -lt -0.15*$scale) 'ground back hand sweeps down and back in a circular push motion'
        $rightBranchSide = [StupidTemplate.Patches.ContactStroke]::SelectBranchArmSide($zero, [UnityEngine.Vector3]::new(1,0,0), [UnityEngine.Vector3]::new(0.25,0.2,1.0)*$scale, $false, $scale)
        $leftBranchSide = [StupidTemplate.Patches.ContactStroke]::SelectBranchArmSide($zero, [UnityEngine.Vector3]::new(1,0,0), [UnityEngine.Vector3]::new(-0.25,0.2,1.0)*$scale, $true, $scale)
        Assert ($rightBranchSide -eq $true -and $leftBranchSide -eq $false) 'branch arm selector strictly picks right arm for right branch and left arm for left branch'
        $gaze75Up = [UnityEngine.Vector3]::new(0, 0.966, 0.259).normalized
        $scaleDir75 = [StupidTemplate.Patches.ContactStroke]::ScalingDirection($gaze75Up, [UnityEngine.Vector3]::new(0,0,-1))
        Assert ($scaleDir75.y -gt 0.98) 'looking 75 degrees up drives straight upward without requiring looking 90 degrees straight up'
        $dwCircle0 = [StupidTemplate.Patches.ContactStroke]::DoubleWallCircularArmOffset(0.0, $true, [UnityEngine.Vector3]::new(-1,0,0), $forward, $scale)
        $dwCircleHalf = [StupidTemplate.Patches.ContactStroke]::DoubleWallCircularArmOffset(0.5, $true, [UnityEngine.Vector3]::new(-1,0,0), $forward, $scale)
        Assert ($dwCircle0.y -gt $dwCircleHalf.y -and $dwCircle0.z -gt 0.05*$scale -and $dwCircleHalf.z -gt 0.05*$scale) 'double-wall circular downward push traces smooth vertical circle in front of torso'
        $dcTarget = $zero
        $dcOk = [StupidTemplate.Patches.ContactStroke]::TryComputeDcBranchDriftTarget([UnityEngine.Vector3]::new(0.2,-0.1,-0.1)*$scale, $zero, $zero, [UnityEngine.Vector3]::new(1,-2,-3)*$scale, $zero, 1.0, $false, 0.0, 1.5, 0.95*$scale, $scale, [ref]$dcTarget, $forward)
        Assert ($dcOk -and $dcTarget.z -lt -0.3*$scale) 'DC branch drift aligns opposite the branch hit travel direction so it propels fast along the hit direction'
    }
}
Assert ((Calls $type 'BuildGroundStrokePose') -match 'HumanGroundArmPose') 'ground pose wires stomach-to-front right arm scoop and close back-hand drive'
Assert ((Calls $type 'ApplySolverHandCommand') -match 'EvaluateDcBranchCyclePose' -and (Calls $type 'ApplySolverHandCommand') -match 'StepHumanMuscleSpring' -and (Calls $type 'UpdateDcBranchDriftState') -match 'TryComputeDcBranchDriftTarget') 'DC Branch wires extend-freeze-return-reDC cycle with muscle-spring smoothing for both controllerTransforms'
Assert ((Calls $type 'UpdatePlayerDetectionAndTactics') -match 'PredictPlayerFuturePosition' -and (Calls $type 'UpdatePlayerDetectionAndTactics') -match 'TryDetectCutOffPinch' -and (Calls $type 'UpdatePlayerDetectionAndTactics') -match 'ChillSpotScore' -and (Calls $type 'UpdatePlayerDetectionAndTactics') -match 'TryComputeTagFlick' -and (Calls $type 'UpdatePlayerDetectionAndTactics') -match 'UpdateTacticalOverlayVisualizer') 'lobby tactics wire prediction, multi-tagger cut-off evasion, chill spot routing, one-arm tag flick and 3D tactical line overlay'
Assert ((Calls $type 'ApplySolverHandCommand') -match 'StepHumanMuscleSpring' -and (Calls $type 'ApplySolverHandCommand') -match 'HumanPhysiologicalTremorOffset') 'DC Branch cycle drives a muscle-spring limb with physiological tremor'
Assert ((Calls $type 'SurfaceRotation') -match 'HumanBiomechanicalWristRotation') 'every hand placement routes through anatomical wrist pronation/follow-through'
Assert ((Calls $type 'BuildGroundStrokePose') -match 'ApplyShoulderElbowArc') 'ground stride bows around the shoulder joint instead of a straight line'
# ── Reach honesty: no arm extended toward a limb the flight will not arrive at ──
Assert ((Calls $type 'PrepareBranchCatchHand') -match 'FirstCatchTime' -and (Calls $type 'PrepareBranchCatchHand') -match 'ShouldStageCatchHand') 'staged catch reach waits for an imminent, reachable catch'
Assert ((Calls $type 'TryCatchCommittedBranch') -match 'ShouldStageCatchHand') 'committed catch hands obey the same imminence rule'
Assert ($contactSource -match 'ShouldStageCatchHand\(catchTime, Vector3\.Distance\(from, staging\)' -and $contactSource -notmatch 'Catch hand staged without an arrival check') 'both catch paths gate on the same arrival test'
# ── Controller follows the body, and unplanted arms never teleport ──
Assert ($pluginSource -match 'rigDelta' -and $pluginSource -match 'lastPlacementRig') 'free hand placement rides the rig instead of lagging behind a fall'
Assert ($pluginSource -match 'bool teleporting = contactStroke && \(\(unplanted' -and $pluginSource -match 'maxHandSpeed') 'a mode hand-off or contact stroke cannot teleport an arm in one frame'
Assert ($pluginSource -match 'TryGroundSupport' -and $pluginSource -match 'float groundProbe =' -and $contactSource -match 'UseFallbackGroundSample') 'ground is measured and struck automatically without requiring downward gaze'
Assert ($pluginSource -match 'DoubleWallOffsets' -and $pluginSource -match 'TryMatchDoubleWallOffsets') 'dedicated Double Wall Offsets are wired for immediate double-wall recognition'
Assert ($pluginSource -match 'hasLeftWall = hasRightWall = false' -and $pluginSource -match 'sideA\.collider == sideB\.collider && corridorWidth') 'same-wall palm pairs fall through to corridor geometry probing'
Assert ((Calls $type 'ExecuteBranchStroke') -match 'SurfaceRotation\(UnityEngine\.Vector3,UnityEngine\.Vector3,System\.Boolean,System\.Boolean,System\.Single\)') 'branch push palms carry the anatomical wrist roll'
Assert ((Calls $type 'BuildWallStrokePose') -match 'SurfaceRotation\(UnityEngine\.Vector3,UnityEngine\.Vector3,System\.Boolean,System\.Boolean,System\.Single\)') 'wall push palms carry the anatomical wrist roll'
Assert ((Calls $type 'AutoBranch') -match 'HumanCadenceModulation') 'ground sprint cadence carries natural human variance'
Assert ((Calls $type 'ExecuteDoubleWallStroke') -match 'SelectDoubleWallStyle' -and (Calls $type 'ExecuteDoubleWallStroke') -match 'DoubleWallStrokeDirection') 'double-wall controller wires adaptive Elevator/Spider/Tux style selection and stroke directions'
Assert ((Calls $type 'ExecuteWallStroke') -match 'RedWallSlipSlapDirection' -and (Calls $type 'ExecuteWallStroke') -match 'IsStructuralCanopySurface') 'wall controller wires red-wall slip-slap direction and structural canopy branching'
$asm.Dispose()
Write-Host "Contact stroke regression OK: $script:checks assertions (72/90/120 Hz, +/-50 degree slopes, up/down target selection, full branch counter-motion, scaling release/pressure, bounded wall handoffs, compiled solver wiring)."
Write-Host 'These are trajectory/assembly checks, NOT a Unity physics or headset playtest.'

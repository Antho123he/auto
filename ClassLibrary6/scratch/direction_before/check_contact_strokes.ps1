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
Assert ((Calls $type 'ExecuteBranchStroke') -match 'TryProjectContact' -and (Calls $type 'ExecuteBranchStroke') -match 'BranchPushTarget') 'branch stroke verifies bark without erasing its inward launch step'
Assert ((Calls $type 'BuildWallStrokePose') -match 'TryProjectContact' -and (Calls $type 'BuildWallStrokePose') -match 'WallPush(Into)?Candidate') 'wall push stays mesh verified and uses resolved-palm counter-motion'
Assert ((Calls $type 'BuildWallStrokePose') -match 'GetLastPosition') 'wall counter-motion starts from native resolved contact'
Assert ((Calls $type 'BuildWallStrokePose') -match 'WallPushTarget' -and (Calls $type 'BuildWallStrokePose') -match 'WallReleaseTarget') 'production wall targets use minimal compression and release before reset'
Assert ((Calls $type 'BuildWallStrokePose') -match 'ReleaseWallHand') 'failed wall projection or reach clears stale controller placement'
Assert ((Calls $type 'ExecuteWallStroke') -match 'ScalingDirection' -and (Calls $type 'ExecuteDoubleWallStroke') -match 'ScalingDirection') 'single and double walls share stable vertical scaling intent'
Assert ((Calls $type 'AutoBranch') -match 'IsOpposingWallPair') 'double-wall selection verifies opposing planes'
Assert ((Calls $type 'BeginBranchStroke') -match 'TryPlanTransfer') 'branch hit-off adapts to actual transfer distance/height'
Assert ((Calls $type 'ExecuteBranchStroke') -match 'PredictPosition' -and (Calls $type 'ExecuteBranchStroke') -match 'TryCatchCommittedBranch') 'branch release monitors travel and starts the next catch early'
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
$contactSource = Get-Content (Join-Path $PSScriptRoot 'ContactLocomotion.cs') -Raw
Assert ($contactSource -notmatch '\bhand\.(hitInfo|hitPoint)\b') 'contact feedback reads lastHitInfo written by the installed native solver'
Assert ($contactSource -match 'if \(confirmed\) branchPushElapsed \+= dt' -and $contactSource -match 'if \(colliding\) \{ wallPushElapsed \+= dt') 'stroke clocks advance only on confirmed contact'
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
        Assert ([Math]::Abs(($palm.y-$candidate.y)*$hz/$scale-5.95) -lt 0.001) 'wall counter-motion is frame-rate/scale consistent'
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
            $target = [StupidTemplate.Patches.ContactStroke]::BranchPushTarget($projected,$n,$launch,$radius,(1.0/$hz))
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
                if ($gaze.y -gt -0.15) { Assert ($travel.y -gt 0.85) 'shallow upward gaze does not collapse into sideways scaling' }
                else { Assert ($travel.y -lt -0.85) 'deliberate downward gaze retains downward scaling intent' }
                $radius = [single](0.03*$scale)
                $surface = [UnityEngine.Vector3]::new(0,2,0)
                foreach ($offset in @(0,$radius)) {
                    $resolved = $surface + $normal*$offset
                    $probe = [StupidTemplate.Patches.ContactStroke]::WallPushIntoCandidate($resolved,$normal,$travel,7,$scale,(1.0/$hz),0)
                    $projected = $probe - $normal*[UnityEngine.Vector3]::Dot(($probe-$surface),$normal)
                    $target = [StupidTemplate.Patches.ContactStroke]::WallPushTarget($resolved,$projected,$normal,$radius,$scale)
                    $step = $resolved-$target
                    $wanted = $travel*(5.95*$scale/$hz)
                    $tangent = $step - $normal*[UnityEngine.Vector3]::Dot($step,$normal)
                    Assert (($tangent-$wanted).magnitude -lt 0.00001) 'mesh verified wall target retains the whole climbing counter-stroke'
                    Assert ([Math]::Abs([UnityEngine.Vector3]::Dot($step,$normal)-0.001*$scale) -lt 0.00001) 'wall pressure is bounded to minimal contact compression, not a radius-sized outward kick'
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
Assert (![StupidTemplate.Patches.ContactStroke]::ShouldSwitchWallHand(0.03,$true)) 'handoff waits until released even if next palm is ready'
Assert ([StupidTemplate.Patches.ContactStroke]::ShouldSwitchWallHand(0.07,$true)) 'handoff accepts confirmed destination contact after release'
Assert (![StupidTemplate.Patches.ContactStroke]::ShouldSwitchWallHand(0.07,$false)) 'missing next contact gets a bounded acquisition interval'
Assert ([StupidTemplate.Patches.ContactStroke]::ShouldSwitchWallHand(0.17,$false)) 'missing next contact cannot deadlock the wall cycle'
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
$asm.Dispose()
Write-Host "Contact stroke regression OK: $script:checks assertions (72/90/120 Hz, +/-50 degree slopes, up/down target selection, full branch counter-motion, scaling release/pressure, bounded wall handoffs, compiled solver wiring)."
Write-Host 'These are trajectory/assembly checks, NOT a Unity physics or headset playtest.'

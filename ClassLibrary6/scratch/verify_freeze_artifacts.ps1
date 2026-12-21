$ErrorActionPreference = 'Stop'
$project = Split-Path $PSScriptRoot -Parent
$release = Join-Path $project 'bin\Release\net472\vynscastingmod.dll'
$debug = Join-Path $project 'bin\Debug\net472\vynscastingmod.dll'
$installed = 'C:\Program Files (x86)\Steam\steamapps\common\Gorilla Tag\BepInEx\plugins\vynscastingmod.dll'
[void][Reflection.Assembly]::LoadFrom((Join-Path $project 'bin\Release\net472\Mono.Cecil.dll'))
$old = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($installed)
$new = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($release)
$dbg = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($debug)
function Body($assembly, $typeName, $methodName) {
    $methods = @($assembly.MainModule.GetType($typeName).Methods | Where-Object Name -eq $methodName)
    ($methods | ForEach-Object { $_.Body.Instructions | ForEach-Object { $_.ToString() } }) -join "`n"
}
try {
    foreach ($method in @('BuildWallStrokePose','StageWallPlant','TryFindWallPlant','ExecuteWallStroke','ExecuteDoubleWallStroke','SetHandPlacement','ExecuteBranchStroke')) {
        if ((Body $old 'StupidTemplate.Patches.HarmonyPatches' $method) -ne (Body $new 'StupidTemplate.Patches.HarmonyPatches' $method)) {
            # ExecuteBranchStroke changes only cached replant state initialization.
            if ($method -ne 'ExecuteBranchStroke') { throw "Accepted method changed: $method" }
        } else { Write-Host "Accepted controller method unchanged: $method" }
    }
    foreach ($method in @('Sample','WallPushCandidate','WallPushIntoCandidate','WallPushTarget','WallTravel','WallCadence','ScalingDirection','NeedsClimbingHandoff','ShouldSwitchWallHand','ShouldRecoverWall','SupportTrackingOffset')) {
        if ((Body $old 'StupidTemplate.Patches.ContactStroke' $method) -ne (Body $new 'StupidTemplate.Patches.ContactStroke' $method)) { throw "Accepted stroke math changed: $method" }
        Write-Host "Accepted stroke math unchanged: $method"
    }
    $guard = Body $new 'StupidTemplate.Patches.HarmonyPatches' 'ApplySolverHandCommand'
    if ($guard -notmatch 'SupportContactTarget') { throw 'Final artifact is missing repaired support consumption.' }
    foreach ($file in @('ContactLocomotion.cs','ContactStroke.cs','check_contact_strokes.ps1')) {
        if ((Get-Item (Join-Path $project $file)).LastWriteTimeUtc -gt (Get-Item $release).LastWriteTimeUtc) { throw "Stale Release artifact: $file" }
        if ((Get-Item (Join-Path $project $file)).LastWriteTimeUtc -gt (Get-Item $debug).LastWriteTimeUtc) { throw "Stale Debug artifact: $file" }
    }
    Write-Host ('Release build ID: ' + $new.MainModule.Mvid)
    Write-Host ('Debug build ID: ' + $dbg.MainModule.Mvid)
    Write-Host ('Release SHA-256: ' + (Get-FileHash $release -Algorithm SHA256).Hash)
    Write-Host ('Debug SHA-256: ' + (Get-FileHash $debug -Algorithm SHA256).Hash)
    Write-Host ('Installed pre-repair SHA-256: ' + (Get-FileHash $installed -Algorithm SHA256).Hash)
} finally { $old.Dispose(); $new.Dispose(); $dbg.Dispose() }
$running = @(Get-Process -Name 'Gorilla*' -ErrorAction SilentlyContinue)
Write-Host ('Gorilla processes at verification: ' + $running.Count)
